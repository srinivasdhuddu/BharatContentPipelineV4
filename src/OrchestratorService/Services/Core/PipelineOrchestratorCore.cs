using Hangfire;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using OrchestratorService.Data;
using SharedLibrary.Constants;
using SharedLibrary.Enums;
using SharedLibrary.Interfaces;
using SharedLibrary.Models;
using SharedLibrary.Models.Database;
using SharedLibrary.Receipts;

namespace OrchestratorService.Services.Core;

/// <summary>
/// Core Pipeline Orchestrator implementation - queue-based execution engine.
/// Follows: "Human decides → System executes → Human reviews only when needed"
/// 
/// CRITICAL STABILITY FEATURES:
/// 1. Sequential Language Execution - Only ONE language runs at a time to prevent API throttling
/// 2. Concurrency Control - DB-level lock prevents duplicate execution
/// 3. Retry Stability - Retries respect IsProcessing lock
/// </summary>
public class PipelineOrchestratorCore : IPipelineOrchestratorCore
{
    private readonly PipelineDbContext _db;
    private readonly IExecutionDispatcher _dispatcher;
    private readonly IRetryStrategy _retryStrategy;
    private readonly IEnumerable<IPipelineStageExecutor> _stageExecutors;
    private readonly PipelineOrchestratorSettings _settings;
    private readonly IJobStatusProjector _jobStatusProjector;
    private readonly IReceiptBus _receiptBus;
    private readonly SharedLibrary.Security.IKeyProvider _keyProvider;
    private readonly ILogger<PipelineOrchestratorCore> _logger;

    public PipelineOrchestratorCore(
        PipelineDbContext db,
        IExecutionDispatcher dispatcher,
        IRetryStrategy retryStrategy,
        IEnumerable<IPipelineStageExecutor> stageExecutors,
        IOptions<PipelineOrchestratorSettings> settings,
        IJobStatusProjector jobStatusProjector,
        IReceiptBus receiptBus,
        SharedLibrary.Security.IKeyProvider keyProvider,
        ILogger<PipelineOrchestratorCore> logger)
    {
        _db = db;
        _dispatcher = dispatcher;
        _retryStrategy = retryStrategy;
        _stageExecutors = stageExecutors;
        _settings = settings.Value;
        _jobStatusProjector = jobStatusProjector;
        _receiptBus = receiptBus;
        _keyProvider = keyProvider;
        _logger = logger;
    }

    /// <summary>
    /// Start a new pipeline for the primary language.
    /// Primary language is the source of truth - all downstream depends on it.
    /// </summary>
    public async Task<Guid> StartPrimaryLanguagePipelineAsync(Guid jobId, Language primaryLanguage, CancellationToken ct = default)
    {
        var job = await _db.Jobs.FirstOrDefaultAsync(j => j.Id == jobId, ct)
            ?? throw new KeyNotFoundException($"Job {jobId} not found.");

        _logger.LogInformation("Starting primary language pipeline. JobId={JobId}, Language={Language}", 
            jobId, primaryLanguage);

        // Create the primary language job
        var languageJob = new LanguageJobEntity
        {
            JobId = jobId,
            Language = primaryLanguage,
            LanguageCode = LanguageConstants.GetCode(primaryLanguage),
            ScriptStatus = StageStatus.Pending,
            TranslationStatus = primaryLanguage == Language.English ? StageStatus.Skipped : StageStatus.Pending,
            VoiceStatus = StageStatus.Pending,
            VideoStatus = StageStatus.Pending,
            ReviewStatus = StageStatus.Pending,
            UploadStatus = StageStatus.Pending,
            MaxRetriesPerStage = _settings.MaxRetriesPerStage
        };

        _db.LanguageJobs.Add(languageJob);
        await _db.SaveChangesAsync(ct);

        // Queue the first stage execution via dispatcher
        _dispatcher.DispatchNextStage(languageJob.Id);

        _logger.LogInformation("Primary language job created. LanguageJobId={LanguageJobId}", languageJob.Id);
        return languageJob.Id;
    }

    /// <summary>
    /// Trigger secondary language pipelines after primary is approved.
    /// CRITICAL CHANGE: Uses SEQUENTIAL execution - only ONE language runs at a time.
    /// This prevents API throttling from OpenAI, Azure TTS, and other providers. // LAW-6-FALLBACK-OK
    /// </summary>
    public async Task TriggerSecondaryLanguagesAsync(Guid jobId, CancellationToken ct = default)
    {
        var job = await _db.Jobs
            .Include(j => j.LanguageVariants)
            .FirstOrDefaultAsync(j => j.Id == jobId, ct)
            ?? throw new KeyNotFoundException($"Job {jobId} not found.");

        // Secondary languages kick off after primary SCRIPT is approved (locked).
        // See docs/PIPELINE_RULES.md §3. The upload-time gate (IsPrimaryLanguageApprovedAsync)
        // is a different milestone and MUST NOT be used here.
        var primaryJob = await _db.LanguageJobs
            .FirstOrDefaultAsync(lj => lj.JobId == jobId && lj.ScriptStatus == StageStatus.Completed, ct);

        if (primaryJob == null)
        {
            _logger.LogWarning("Cannot trigger secondary languages - primary script not locked. JobId={JobId}", jobId);
            throw new InvalidOperationException("Primary language script must be approved (locked) before triggering secondary languages.");
        }

        _logger.LogInformation(
            "Triggering secondary languages. JobId={JobId}, PrimaryLanguage={PrimaryLanguage}, SequentialMode={Sequential}", 
            jobId, primaryJob.Language, _settings.SequentialLanguageExecution);

        // Create language jobs for all other languages
        var allLanguages = Enum.GetValues<Language>().Where(l => l != primaryJob.Language).ToList();
        var languageJobs = new List<LanguageJobEntity>();

        // Track the order for sequential execution
        int queueOrder = 0;
        foreach (var language in allLanguages)
        {
            var existingJob = await _db.LanguageJobs
                .FirstOrDefaultAsync(lj => lj.JobId == jobId && lj.Language == language, ct);

            if (existingJob != null)
            {
                _logger.LogDebug("Language job already exists. Language={Language}", language);
                continue;
            }

            var languageJob = new LanguageJobEntity
            {
                JobId = jobId,
                Language = language,
                LanguageCode = LanguageConstants.GetCode(language),
                // Script stage is inherited from primary (skipped for secondary)
                ScriptStatus = StageStatus.Skipped,
                // Secondary languages need localization
                TranslationStatus = StageStatus.Pending,
                VoiceStatus = StageStatus.Pending,
                VideoStatus = StageStatus.Pending,
                ReviewStatus = StageStatus.Pending,
                UploadStatus = StageStatus.Pending,
                MaxRetriesPerStage = _settings.MaxRetriesPerStage,
                QueueOrder = queueOrder++ // Track order for sequential processing
            };

            languageJobs.Add(languageJob);
        }

        if (languageJobs.Count > 0)
        {
            _db.LanguageJobs.AddRange(languageJobs);
            await _db.SaveChangesAsync(ct);

            _logger.LogInformation("Created {Count} secondary language jobs. JobId={JobId}", 
                languageJobs.Count, jobId);

            // CRITICAL: Use sequential execution to prevent API throttling
            if (_settings.SequentialLanguageExecution)
            {
                // Start only the FIRST language - rest will be triggered on completion
                _dispatcher.DispatchNextPendingLanguage(jobId);
            }
            else
            {
                // Legacy parallel execution (NOT recommended)
                _logger.LogWarning("Using parallel execution - may cause API throttling. JobId={JobId}", jobId);
                foreach (var lj in languageJobs)
                {
                    _dispatcher.DispatchNextStage(lj.Id);
                }
            }
        }
    }

    /// <summary>
    /// Process the next pending language in the sequential queue.
    /// CRITICAL: Only ONE language runs at a time to prevent API throttling.
    /// Called automatically when a language completes.
    /// </summary>
    [AutomaticRetry(Attempts = 0)]
    public async Task ProcessNextPendingLanguageAsync(Guid jobId, CancellationToken ct = default)
    {
        // CONCURRENCY CHECK: First verify no language is currently processing for this job
        var processingLanguage = await _db.LanguageJobs
            .Where(lj => lj.JobId == jobId)
            .Where(lj => lj.ScriptStatus == StageStatus.Processing ||
                         lj.TranslationStatus == StageStatus.Processing ||
                         lj.VoiceStatus == StageStatus.Processing ||
                         lj.VideoStatus == StageStatus.Processing ||
                         lj.ReviewStatus == StageStatus.Processing ||
                         lj.UploadStatus == StageStatus.Processing)
            .FirstOrDefaultAsync(ct);

        if (processingLanguage != null)
        {
            _logger.LogDebug(
                "Another language is already processing. JobId={JobId}, ProcessingLanguageJobId={ProcessingId}, Language={Language}",
                jobId, processingLanguage.Id, processingLanguage.Language);
            return;
        }

        // Find the next pending SECONDARY language (ScriptStatus == Skipped means it's secondary)
        // that has AUTO-EXECUTABLE work to do (Translation, Voice, or Video pending)
        // Ordered by QueueOrder for predictable sequential processing
        // Note: We use explicit status checks instead of computed properties (IsComplete, HasFailures) 
        // because EF Core can't translate those to SQL
        var nextLanguage = await _db.LanguageJobs
            .Where(lj => lj.JobId == jobId)
            .Where(lj => lj.ScriptStatus == StageStatus.Skipped) // Secondary languages have ScriptStatus = Skipped
            // Must have pending auto-executable work (Translation, Voice, or Video)
            // Review and Upload are NOT auto-executable - they require manual approval
            .Where(lj => 
                lj.TranslationStatus == StageStatus.Pending ||
                lj.TranslationStatus == StageStatus.Retrying ||
                lj.VoiceStatus == StageStatus.Pending ||
                lj.VoiceStatus == StageStatus.Retrying ||
                lj.VideoStatus == StageStatus.Pending ||
                lj.VideoStatus == StageStatus.Retrying)
            .Where(lj => 
                // Not permanently failed (equivalent to !HasFailures || NextRetryAt != null)
                (lj.ScriptStatus != StageStatus.Failed &&
                 lj.TranslationStatus != StageStatus.Failed &&
                 lj.VoiceStatus != StageStatus.Failed &&
                 lj.VideoStatus != StageStatus.Failed &&
                 lj.ReviewStatus != StageStatus.Failed &&
                 lj.UploadStatus != StageStatus.Failed) ||
                lj.NextRetryAt != null)
            .OrderBy(lj => lj.QueueOrder)
            .ThenBy(lj => lj.CreatedAt)
            .FirstOrDefaultAsync(ct);

        if (nextLanguage == null)
        {
            _logger.LogInformation("All secondary languages complete or failed. JobId={JobId}", jobId);
            return;
        }

        _logger.LogInformation(
            "Starting next language in queue. JobId={JobId}, LanguageJobId={LanguageJobId}, Language={Language}, QueueOrder={Order}",
            jobId, nextLanguage.Id, nextLanguage.Language, nextLanguage.QueueOrder);

        _dispatcher.DispatchNextStage(nextLanguage.Id);
    }

    /// <summary>
    /// Execute the next pending stage for a language job.
    /// Core execution loop - detects next stage, executes, handles result.
    /// 
    /// CRITICAL: Includes concurrency control to prevent duplicate execution.
    /// </summary>
    [AutomaticRetry(Attempts = 0)] // We handle retries ourselves
    public async Task ExecuteNextStageAsync(Guid languageJobId, CancellationToken ct = default)
    {
        var languageJob = await _db.LanguageJobs
            .Include(lj => lj.Job)
            .FirstOrDefaultAsync(lj => lj.Id == languageJobId, ct);

        if (languageJob == null)
        {
            _logger.LogWarning("Language job not found. LanguageJobId={LanguageJobId}", languageJobId);
            return;
        }

        // ══════════════════════════════════════════════════════════════════════════
        // CRITICAL: CONCURRENCY CONTROL - Prevent duplicate execution
        // ══════════════════════════════════════════════════════════════════════════
        
        // Check 1: Is THIS language job already processing?
        if (languageJob.IsProcessing)
        {
            _logger.LogDebug(
                "Language job already processing, skipping duplicate execution. LanguageJobId={LanguageJobId}",
                languageJobId);
            return;
        }

        // Check 2: For sequential execution mode, check if ANY other language is processing for this job
        if (_settings.SequentialLanguageExecution)
        {
            var anotherProcessing = await _db.LanguageJobs
                .Where(lj => lj.JobId == languageJob.JobId)
                .Where(lj => lj.Id != languageJobId)
                .Where(lj => lj.ScriptStatus == StageStatus.Processing ||
                             lj.TranslationStatus == StageStatus.Processing ||
                             lj.VoiceStatus == StageStatus.Processing ||
                             lj.VideoStatus == StageStatus.Processing ||
                             lj.ReviewStatus == StageStatus.Processing ||
                             lj.UploadStatus == StageStatus.Processing)
                .AnyAsync(ct);

            if (anotherProcessing)
            {
                _logger.LogDebug(
                    "Another language is already processing for this job, skipping. " +
                    "LanguageJobId={LanguageJobId}, JobId={JobId}",
                    languageJobId, languageJob.JobId);
                return;
            }
        }

        // Check if job is complete
        if (await IsLanguageJobCompleteAsync(languageJobId, ct))
        {
            _logger.LogInformation("Language job already complete. LanguageJobId={LanguageJobId}", languageJobId);
            
            // For sequential execution, trigger next pending language
            if (_settings.SequentialLanguageExecution)
            {
                _dispatcher.DispatchNextPendingLanguage(languageJob.JobId);
            }
            return;
        }

        // Get next stage to execute
        var nextStage = await GetNextExecutableStageAsync(languageJobId, ct);
        if (nextStage == null)
        {
            _logger.LogInformation("No more stages to execute. LanguageJobId={LanguageJobId}", languageJobId);
            return;
        }

        _logger.LogInformation("Executing stage. LanguageJobId={LanguageJobId}, Stage={Stage}", 
            languageJobId, nextStage.Value);

        // Find the executor for this stage
        var executor = _stageExecutors.FirstOrDefault(e => e.Stage == nextStage.Value);
        if (executor == null)
        {
            _logger.LogError("No executor found for stage. Stage={Stage}", nextStage.Value);
            await MarkStageFailed(languageJob, nextStage.Value, "NO_EXECUTOR", "No executor found for stage", ct);
            return;
        }

        // Check prerequisites
        if (!await executor.ValidatePrerequisitesAsync(languageJobId, ct))
        {
            _logger.LogWarning("Prerequisites not met for stage. LanguageJobId={LanguageJobId}, Stage={Stage}", 
                languageJobId, nextStage.Value);
            return;
        }

        // Create execution context
        var context = new StageExecutionContext
        {
            JobId = languageJob.JobId,
            LanguageJobId = languageJobId,
            Language = languageJob.Language,
            LanguageCode = languageJob.LanguageCode,
            IsPrimaryLanguage = languageJob.ScriptStatus != StageStatus.Skipped,
            AttemptNumber = languageJob.CurrentStageRetryCount + 1,
            IsRetry = languageJob.CurrentStageRetryCount > 0
        };

        // Record stage execution start
        var execution = new StageExecutionEntity
        {
            LanguageJobId = languageJobId,
            Stage = nextStage.Value.ToString(),
            AttemptNumber = context.AttemptNumber,
            Status = StageStatus.Processing,
            IsRetry = context.IsRetry,
            RetryDelaySeconds = languageJob.RetryBackoffSeconds,
            RetryReason = languageJob.LastErrorMessage
        };
        _db.StageExecutions.Add(execution);
        await UpdateStageStatus(languageJob, nextStage.Value, StageStatus.Processing, ct);

        try
        {
            // Execute the stage
            var result = await executor.ExecuteAsync(context, ct);

            // Record execution completion
            execution.Status = result.ResultStatus;
            execution.CompletedAt = DateTime.UtcNow;
            execution.DurationMs = (long)(DateTime.UtcNow - execution.StartedAt).TotalMilliseconds;
            execution.CostUsd = result.CostUsd;
            execution.TokensConsumed = result.TokensConsumed;
            execution.CharactersProcessed = result.CharactersProcessed;

            // RCOS-L1 — publish a signed StageOutcomeReceipt to the receipt bus.
            // Ns: cinema.rcos.receipts.stage. One real POST /api/orchestrator/jobs
            // therefore emits one receipt per executed stage (≥6 across
            // Script/Translation/Voice/Video/Review/Upload) plus one per language,
            // satisfying the DoD ≥7-receipts target. Best-effort: bus failure
            // MUST NOT fail the stage; the orchestrator stays the source of truth
            // and the bus is an audit sidecar.
            try
            {
                var unsigned = new StageOutcomeReceipt(
                    Schema: StageOutcomeReceiptSigner.Schema,
                    JobId: languageJob.JobId.ToString(),
                    LanguageJobId: languageJobId.ToString(),
                    Stage: nextStage.Value.ToString(),
                    LanguageCode: languageJob.LanguageCode ?? string.Empty,
                    AttemptNumber: context.AttemptNumber,
                    Success: result.Success,
                    ResultStatus: result.ResultStatus.ToString(),
                    ErrorCode: result.ErrorCode,
                    ExecutedAtUtcIso: DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffffffZ", System.Globalization.CultureInfo.InvariantCulture),
                    DurationMs: execution.DurationMs ?? 0,
                    ContentHashBlake2b: string.Empty,
                    SignatureHex: string.Empty);

                var keys = _keyProvider.GetReceiptSigningKeys();
                var signed = StageOutcomeReceiptSigner.Sign(unsigned, keys.D, keys.E, keys.N);
                var canonicalJsonBytes = StageOutcomeReceiptSigner.CanonicalJson(signed);
                var envelope = new ReceiptEnvelope(
                    Schema: signed.Schema,
                    JobId: signed.JobId,
                    Hash: signed.ContentHashBlake2b,
                    SignatureHex: signed.SignatureHex,
                    SignedAtUtcIso: signed.ExecutedAtUtcIso,
                    CanonicalJson: System.Text.Encoding.UTF8.GetString(canonicalJsonBytes));
                await _receiptBus.PublishAsync(envelope, ct);
            }
            catch (Exception receiptEx)
            {
                _logger.LogWarning(receiptEx,
                    "cinema.rcos.receipts.stage publish failed (non-fatal). LanguageJobId={LanguageJobId}, Stage={Stage}",
                    languageJobId, nextStage.Value);
            }

            if (result.Success)
            {
                await HandleSuccessfulExecution(languageJob, nextStage.Value, result, executor.RequiresApproval, ct);
            }
            else
            {
                execution.ErrorCode = result.ErrorCode;
                execution.ErrorMessage = result.ErrorMessage;
                await HandleFailedExecution(languageJob, nextStage.Value, result, ct);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Stage execution failed with exception. LanguageJobId={LanguageJobId}, Stage={Stage}", 
                languageJobId, nextStage.Value);

            execution.Status = StageStatus.Failed;
            execution.CompletedAt = DateTime.UtcNow;
            execution.DurationMs = (long)(DateTime.UtcNow - execution.StartedAt).TotalMilliseconds;
            execution.ErrorCode = "EXCEPTION";
            execution.ErrorMessage = ex.Message;
            execution.StackTrace = ex.StackTrace;

            var result = StageExecutionResult.Failed("EXCEPTION", ex.Message, 
                _retryStrategy.IsRetryable("EXCEPTION", ex.Message));
            await HandleFailedExecution(languageJob, nextStage.Value, result, ct);
        }

        await SaveChangesWithRetryAsync(ct);
    }

    /// <summary>
    /// Retry a failed stage with exponential backoff.
    /// </summary>
    public async Task RetryStageAsync(Guid languageJobId, PipelineStage stage, CancellationToken ct = default)
    {
        var languageJob = await _db.LanguageJobs
            .FirstOrDefaultAsync(lj => lj.Id == languageJobId, ct)
            ?? throw new KeyNotFoundException($"Language job {languageJobId} not found.");

        var currentStatus = GetStageStatus(languageJob, stage);
        if (currentStatus != StageStatus.Failed && currentStatus != StageStatus.Retrying)
        {
            _logger.LogWarning("Stage not in failed or retrying state. LanguageJobId={LanguageJobId}, Stage={Stage}, Status={Status}", 
                languageJobId, stage, currentStatus);
            return;
        }

        _logger.LogInformation("Manual retry triggered. LanguageJobId={LanguageJobId}, Stage={Stage}", 
            languageJobId, stage);

        // Reset stage status and retry tracking
        languageJob.CurrentRetryStage = stage.ToString();
        languageJob.CurrentStageRetryCount = 0;
        languageJob.LastErrorMessage = null;
        languageJob.LastErrorCode = null;
        languageJob.NextRetryAt = null;
        languageJob.RetryBackoffSeconds = 0;
        
        await UpdateStageStatus(languageJob, stage, StageStatus.Pending, ct);
        
        // CRITICAL: Check concurrency before queueing retry
        // The retry will only execute if no other language is processing
        _dispatcher.DispatchNextStage(languageJobId);
    }

    /// <summary>
    /// Resume a paused or failed job from its current state.
    /// </summary>
    public async Task ResumeJobAsync(Guid jobId, CancellationToken ct = default)
    {
        var languageJobs = await _db.LanguageJobs
            .Where(lj => lj.JobId == jobId)
            .ToListAsync(ct);

        // For sequential mode, only dispatch for the next pending language
        if (_settings.SequentialLanguageExecution)
        {
            _dispatcher.DispatchNextPendingLanguage(jobId);
            _logger.LogInformation("Job resumed (sequential mode). JobId={JobId}", jobId);
            return;
        }

        // Legacy parallel mode
        foreach (var lj in languageJobs)
        {
            // Skip completed language jobs
            if (await IsLanguageJobCompleteAsync(lj.Id, ct))
                continue;

            // Check if there's a pending stage to execute
            var nextStage = await GetNextExecutableStageAsync(lj.Id, ct);
            if (nextStage != null)
            {
                _dispatcher.DispatchNextStage(lj.Id);
            }
        }

        _logger.LogInformation("Job resumed. JobId={JobId}, LanguageJobs={Count}", jobId, languageJobs.Count);
    }

    /// <summary>
    /// Get the next executable stage for a language job.
    /// Respects stage order and approval gates.
    /// </summary>
    public async Task<PipelineStage?> GetNextExecutableStageAsync(Guid languageJobId, CancellationToken ct = default)
    {
        var languageJob = await _db.LanguageJobs
            .FirstOrDefaultAsync(lj => lj.Id == languageJobId, ct);

        if (languageJob == null)
            return null;

        // Stage order: Script → Translation → Voice → Video → Review → Upload
        var stages = new[]
        {
            (PipelineStage.Script, languageJob.ScriptStatus),
            (PipelineStage.Translation, languageJob.TranslationStatus),
            (PipelineStage.Voice, languageJob.VoiceStatus),
            (PipelineStage.Video, languageJob.VideoStatus),
            (PipelineStage.Review, languageJob.ReviewStatus),
            (PipelineStage.Upload, languageJob.UploadStatus)
        };

        foreach (var (stage, status) in stages)
        {
            // Skip completed or skipped stages
            if (status == StageStatus.Completed || status == StageStatus.Skipped)
                continue;

            // REVIEW & UPLOAD require manual approval - don't auto-execute
            // They should only be triggered via the approval API endpoints
            if (stage == PipelineStage.Review || stage == PipelineStage.Upload)
            {
                // If pending, stop here - waiting for manual action
                if (status == StageStatus.Pending)
                    return null;
                
                // If awaiting edit or failed, also stop
                if (status == StageStatus.AwaitingEdit || status == StageStatus.Failed)
                    return null;
                    
                // If processing, stop (already running)
                if (status == StageStatus.Processing)
                    return null;
                    
                continue; // Skip to check next stage
            }

            // If a stage is pending, that's the next one
            if (status == StageStatus.Pending)
                return stage;

            // If a stage is retrying and retry time has passed, execute it.
            // NOTE: NextRetryAt may be NULL when a stage was reset to Retrying by
            // an external recovery path (e.g. orchestrator restart while a
            // long-running poll loop was in flight). NULL is treated as "due
            // immediately" so the stage doesn't get permanently stuck.
            if (status == StageStatus.Retrying &&
                (languageJob.NextRetryAt == null || languageJob.NextRetryAt <= DateTime.UtcNow))
                return stage;

            // If a stage is awaiting edit, stop (user intervention needed)
            if (status == StageStatus.AwaitingEdit)
                return null;

            // If a stage failed and is not retrying, stop
            if (status == StageStatus.Failed)
                return null;

            // If a stage is processing, stop (already running)
            if (status == StageStatus.Processing)
                return null;
        }

        return null;
    }

    /// <summary>
    /// Check if all stages are complete for a language job.
    /// </summary>
    public async Task<bool> IsLanguageJobCompleteAsync(Guid languageJobId, CancellationToken ct = default)
    {
        var languageJob = await _db.LanguageJobs
            .FirstOrDefaultAsync(lj => lj.Id == languageJobId, ct);

        if (languageJob == null)
            return false;

        return languageJob.UploadStatus == StageStatus.Completed ||
               languageJob.UploadStatus == StageStatus.Skipped;
    }

    /// <summary>
    /// Check if primary language pipeline is complete and approved.
    /// This is the APPROVAL GATE for secondary languages.
    /// </summary>
    public async Task<bool> IsPrimaryLanguageApprovedAsync(Guid jobId, CancellationToken ct = default)
    {
        // Find the primary language job (the one with ScriptStatus != Skipped)
        var primaryJob = await _db.LanguageJobs
            .FirstOrDefaultAsync(lj => lj.JobId == jobId && lj.ScriptStatus != StageStatus.Skipped, ct);

        if (primaryJob == null)
            return false;

        // Primary is approved when:
        // 1. All stages up to Review are complete
        // 2. Review has passed
        // 3. User has approved for upload
        return primaryJob.ReviewStatus == StageStatus.Completed &&
               primaryJob.IsApprovedForUpload;
    }

    /// <summary>
    /// Process scheduled retries (called by background worker).
    /// CRITICAL: Respects sequential execution and concurrency control.
    /// </summary>
    [AutomaticRetry(Attempts = 0)]
    public async Task ProcessScheduledRetriesAsync(CancellationToken ct = default)
    {
        var dueRetries = await _db.LanguageJobs
            .Where(lj => lj.NextRetryAt != null && lj.NextRetryAt <= DateTime.UtcNow)
            .Take(20) // Process batch of 20
            .ToListAsync(ct);

        foreach (var lj in dueRetries)
        {
            // For sequential mode, check if another language is processing for this job
            if (_settings.SequentialLanguageExecution)
            {
                var anotherProcessing = await _db.LanguageJobs
                    .Where(other => other.JobId == lj.JobId)
                    .Where(other => other.Id != lj.Id)
                    .Where(other => other.ScriptStatus == StageStatus.Processing ||
                                    other.TranslationStatus == StageStatus.Processing ||
                                    other.VoiceStatus == StageStatus.Processing ||
                                    other.VideoStatus == StageStatus.Processing ||
                                    other.ReviewStatus == StageStatus.Processing ||
                                    other.UploadStatus == StageStatus.Processing)
                    .AnyAsync(ct);

                if (anotherProcessing)
                {
                    _logger.LogDebug(
                        "Skipping retry - another language is processing. LanguageJobId={LanguageJobId}",
                        lj.Id);
                    continue;
                }
            }

            _dispatcher.DispatchNextStage(lj.Id);

            _logger.LogInformation("Scheduled retry queued. LanguageJobId={LanguageJobId}, Stage={Stage}", 
                lj.Id, lj.CurrentRetryStage);
        }
    }

    // ═══════════════════════════════════════════════════════════════════════════════════════════
    // PRIVATE HELPERS
    // ═══════════════════════════════════════════════════════════════════════════════════════════

    private async Task HandleSuccessfulExecution(
        LanguageJobEntity languageJob, 
        PipelineStage stage, 
        StageExecutionResult result,
        bool requiresApproval,
        CancellationToken ct)
    {
        _logger.LogInformation("Stage completed successfully. LanguageJobId={LanguageJobId}, Stage={Stage}", 
            languageJob.Id, stage);

        // Reset retry tracking
        languageJob.CurrentRetryStage = null;
        languageJob.CurrentStageRetryCount = 0;
        languageJob.LastErrorMessage = null;
        languageJob.LastErrorCode = null;
        languageJob.NextRetryAt = null;
        languageJob.RetryBackoffSeconds = 0;

        // If stage requires approval, set status to AwaitingEdit instead of Completed
        var finalStatus = (requiresApproval || result.ResultStatus == StageStatus.AwaitingEdit)
            ? StageStatus.AwaitingEdit
            : result.ResultStatus;
        
        await UpdateStageStatus(languageJob, stage, finalStatus, ct);

        // If stage requires approval, stop and wait
        if (requiresApproval || result.ResultStatus == StageStatus.AwaitingEdit)
        {
            _logger.LogInformation("Stage requires approval. LanguageJobId={LanguageJobId}, Stage={Stage}", 
                languageJob.Id, stage);
            return;
        }

        // Check if this language job is now complete
        var isJobComplete = stage == PipelineStage.Upload && result.ResultStatus == StageStatus.Completed;
        
        if (isJobComplete && _settings.SequentialLanguageExecution)
        {
            // CRITICAL: For sequential mode, trigger the next pending language when one completes
            _logger.LogInformation(
                "Language job completed, triggering next pending language. LanguageJobId={LanguageJobId}, JobId={JobId}",
                languageJob.Id, languageJob.JobId);
            
            _dispatcher.DispatchNextPendingLanguage(languageJob.JobId);
        }
        else
        {
            // Queue the next stage for this language
            _dispatcher.DispatchNextStage(languageJob.Id);
        }
    }

    private async Task HandleFailedExecution(
        LanguageJobEntity languageJob, 
        PipelineStage stage, 
        StageExecutionResult result,
        CancellationToken ct)
    {
        languageJob.LastErrorCode = result.ErrorCode;
        languageJob.LastErrorMessage = result.ErrorMessage;
        languageJob.TotalRetryCount++;

        // Check if we should retry
        if (result.IsRetryable && 
            languageJob.CurrentStageRetryCount < languageJob.MaxRetriesPerStage &&
            _retryStrategy.IsRetryable(result.ErrorCode, result.ErrorMessage))
        {
            languageJob.CurrentStageRetryCount++;
            languageJob.CurrentRetryStage = stage.ToString();

            var delay = _retryStrategy.CalculateNextDelay(languageJob.CurrentStageRetryCount, result.ErrorCode);
            languageJob.RetryBackoffSeconds = (int)delay.TotalSeconds;
            languageJob.NextRetryAt = DateTime.UtcNow.Add(delay);

            await UpdateStageStatus(languageJob, stage, StageStatus.Retrying, ct);

            _logger.LogWarning(
                "Stage failed, scheduling retry. LanguageJobId={LanguageJobId}, Stage={Stage}, " +
                "Attempt={Attempt}, RetryAt={RetryAt}, Error={Error}",
                languageJob.Id, stage, languageJob.CurrentStageRetryCount, 
                languageJob.NextRetryAt, result.ErrorMessage);

            // Schedule the retry with delay via dispatcher
            // CRITICAL: The retry will respect concurrency controls when it executes
            _dispatcher.DispatchNextStageWithDelay(languageJob.Id, delay);
        }
        else
        {
            // Permanent failure
            await UpdateStageStatus(languageJob, stage, StageStatus.Failed, ct);

            _logger.LogError(
                "Stage permanently failed. LanguageJobId={LanguageJobId}, Stage={Stage}, Error={Error}",
                languageJob.Id, stage, result.ErrorMessage);

            // For sequential execution, try to move to the next language even if this one failed
            if (_settings.SequentialLanguageExecution)
            {
                _logger.LogInformation(
                    "Moving to next pending language after failure. JobId={JobId}", 
                    languageJob.JobId);
                _dispatcher.DispatchNextPendingLanguage(languageJob.JobId);
            }
        }
    }

    private async Task MarkStageFailed(
        LanguageJobEntity languageJob, 
        PipelineStage stage, 
        string errorCode, 
        string errorMessage,
        CancellationToken ct)
    {
        languageJob.LastErrorCode = errorCode;
        languageJob.LastErrorMessage = errorMessage;
        await UpdateStageStatus(languageJob, stage, StageStatus.Failed, ct);
    }

    private async Task UpdateStageStatus(
        LanguageJobEntity languageJob, 
        PipelineStage stage, 
        StageStatus status,
        CancellationToken ct)
    {
        // CRITICAL: Use direct SQL update to avoid EF Core tracking/concurrency issues
        // This is more reliable when multiple processes may be touching the same entity
        var statusColumn = stage switch
        {
            PipelineStage.Script => "ScriptStatus",
            PipelineStage.Translation => "TranslationStatus",
            PipelineStage.Voice => "VoiceStatus",
            PipelineStage.Video => "VideoStatus",
            PipelineStage.Review => "ReviewStatus",
            PipelineStage.Upload => "UploadStatus",
            _ => throw new ArgumentOutOfRangeException(nameof(stage))
        };
        
        await _db.Database.ExecuteSqlRawAsync(
            $"UPDATE LanguageJobs SET {statusColumn} = @p0, UpdatedAt = @p1 WHERE Id = @p2",
            [(int)status, DateTime.UtcNow, languageJob.Id]);
        
        // Update the in-memory entity to stay consistent
        switch (stage)
        {
            case PipelineStage.Script:
                languageJob.ScriptStatus = status;
                break;
            case PipelineStage.Translation:
                languageJob.TranslationStatus = status;
                break;
            case PipelineStage.Voice:
                languageJob.VoiceStatus = status;
                break;
            case PipelineStage.Video:
                languageJob.VideoStatus = status;
                break;
            case PipelineStage.Review:
                languageJob.ReviewStatus = status;
                break;
            case PipelineStage.Upload:
                languageJob.UploadStatus = status;
                break;
        }
        languageJob.UpdatedAt = DateTime.UtcNow;

        // ── Roll up per-language stage status → Job.Status / Job.ContentStatus ──
        // See docs/PIPELINE_RULES.md §8. This is what drives the dashboard.
        try
        {
            await _jobStatusProjector.ProjectAsync(languageJob.JobId, ct);
        }
        catch (Exception ex)
        {
            // Projection is best-effort — never fail the stage transition because of it.
            _logger.LogWarning(ex,
                "Job status projection failed (non-fatal). JobId={JobId}, LanguageJobId={LanguageJobId}, Stage={Stage}",
                languageJob.JobId, languageJob.Id, stage);
        }
    }

    /// <summary>
    /// Save changes with retry logic for concurrency conflicts.
    /// When a DbUpdateConcurrencyException occurs, reload the entity and retry.
    /// </summary>
    private async Task SaveChangesWithRetryAsync(CancellationToken ct, int maxRetries = 3)
    {
        for (int attempt = 0; attempt < maxRetries; attempt++)
        {
            try
            {
                await _db.SaveChangesAsync(ct);
                return;
            }
            catch (DbUpdateConcurrencyException ex)
            {
                _logger.LogWarning(ex, "Concurrency conflict during save (attempt {Attempt}/{MaxRetries})", 
                    attempt + 1, maxRetries);

                foreach (var entry in ex.Entries)
                {
                    // Reload the entity from the database to get current values
                    await entry.ReloadAsync(ct);
                }

                if (attempt == maxRetries - 1)
                {
                    _logger.LogError(ex, "Failed to save changes after {MaxRetries} attempts", maxRetries);
                    throw;
                }

                // Small delay before retry
                await Task.Delay(100 * (attempt + 1), ct);
            }
        }
    }

    private static StageStatus GetStageStatus(LanguageJobEntity languageJob, PipelineStage stage)
    {
        return stage switch
        {
            PipelineStage.Script => languageJob.ScriptStatus,
            PipelineStage.Translation => languageJob.TranslationStatus,
            PipelineStage.Voice => languageJob.VoiceStatus,
            PipelineStage.Video => languageJob.VideoStatus,
            PipelineStage.Review => languageJob.ReviewStatus,
            PipelineStage.Upload => languageJob.UploadStatus,
            _ => StageStatus.Pending
        };
    }
}
