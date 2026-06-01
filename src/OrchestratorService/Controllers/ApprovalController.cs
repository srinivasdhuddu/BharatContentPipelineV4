using Microsoft.AspNetCore.Authorization;
using SharedLibrary.Security;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OrchestratorService.Data;
using OrchestratorService.Services.Core;
using SharedLibrary.Contracts.Feedback.V1;
using SharedLibrary.Contracts.Quality.V1;
using SharedLibrary.DTOs;
using SharedLibrary.Enums;
using SharedLibrary.Intelligence.Feedback;
using SharedLibrary.Intelligence.Quality;
using SharedLibrary.Interfaces;
using SharedLibrary.Models;

namespace OrchestratorService.Controllers;

/// <summary>
/// Approval controller - handles all approval gates in the pipeline.
/// CRITICAL: Primary language must be approved before secondary languages trigger.
/// </summary>
[Authorize(Roles = BharatRoles.ReviewerOrAbove)]
[ApiController]
[Route("api/[controller]")]
public class ApprovalController : ControllerBase
{
    private readonly PipelineDbContext _db;
    private readonly IPipelineOrchestratorCore _orchestratorCore;
    private readonly IVersioningService _versioningService;
    private readonly IProvenanceService _provenanceService;
    private readonly IExecutionDispatcher _dispatcher;
    private readonly IFeedbackEngine _feedback;
    private readonly IQualityGate _qualityGate;
    private readonly ILogger<ApprovalController> _logger;

    public ApprovalController(
        PipelineDbContext db,
        IPipelineOrchestratorCore orchestratorCore,
        IVersioningService versioningService,
        IProvenanceService provenanceService,
        IExecutionDispatcher dispatcher,
        IFeedbackEngine feedback,
        IQualityGate qualityGate,
        ILogger<ApprovalController> logger)
    {
        _db = db;
        _orchestratorCore = orchestratorCore;
        _versioningService = versioningService;
        _provenanceService = provenanceService;
        _dispatcher = dispatcher;
        _feedback = feedback;
        _qualityGate = qualityGate;
        _logger = logger;
    }

    // ═══════════════════════════════════════════════════════════════════════════
    // PRIMARY LANGUAGE APPROVAL - CRITICAL GATE
    // ═══════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Approve the primary language script and lock it.
    /// This is the CRITICAL APPROVAL GATE - triggers secondary languages.
    /// The approved script becomes the source of truth.
    /// </summary>
    [HttpPost("jobs/{jobId:guid}/primary/approve")]
    [ProducesResponseType(200)]
    [ProducesResponseType(400)]
    public async Task<IActionResult> ApprovePrimaryLanguage(
        Guid jobId,
        [FromBody] PrimaryApprovalRequest request,
        CancellationToken ct)
    {
        // Find the primary language job (script status != Skipped).
        // Primary is the one the user picked at creation — it is the ONLY language job that
        // exists until this gate passes and secondaries are spawned.
        var primaryJob = await _db.LanguageJobs
            .FirstOrDefaultAsync(lj => lj.JobId == jobId && lj.ScriptStatus != StageStatus.Skipped, ct);

        if (primaryJob == null)
            return NotFound(new { error = "Primary language job not found." });

        // The primary-language approval gate is a SCRIPT-STAGE gate (see docs/PIPELINE_RULES.md §3).
        // It fires when the primary script is AwaitingEdit, BEFORE voice/video/review run.
        // Allow re-approval only if the stage is still awaiting or already completed (idempotent).
        if (primaryJob.ScriptStatus != StageStatus.AwaitingEdit &&
            primaryJob.ScriptStatus != StageStatus.Completed)
        {
            return BadRequest(new
            {
                error = $"Primary script is not ready for approval. Current ScriptStatus = {primaryJob.ScriptStatus}. " +
                        "Approval is only valid when ScriptStatus is AwaitingEdit (script generated, waiting for human)."
            });
        }

        // Get the active script version
        var scriptVersion = await _versioningService.GetActiveScriptVersionAsync(jobId, ct);
        if (scriptVersion == null)
            return BadRequest(new { error = "No script version found to approve." });

        if (request.Approved)
        {
            // LOCK the script — it becomes the source of truth for translation.
            await _versioningService.LockScriptVersionAsync(scriptVersion.Id, ct);

            // Advance the Script stage to Completed so the dispatcher can queue the next stage
            // (Translation for non-English primaries, Voice for English primaries — handled by
            // the stage executors themselves). ReviewStatus stays Pending until Review runs.
            primaryJob.ScriptStatus = StageStatus.Completed;
            primaryJob.UpdatedAt    = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);

            // Record provenance
            await _provenanceService.RecordHumanActionAsync(new ProvenanceEntry
            {
                JobId = jobId,
                LanguageJobId = primaryJob.Id,
                Language = primaryJob.Language,
                Action = ProvenanceAction.PrimaryLanguageApproved,
                Description = "Primary language script approved and locked",
                ReviewDuration = request.ReviewDurationSeconds.HasValue
                    ? TimeSpan.FromSeconds(request.ReviewDurationSeconds.Value)
                    : null
            }, ct);

            _logger.LogInformation("Primary script approved. JobId={JobId}, Language={Language}",
                jobId, primaryJob.Language);

            // FB.Wire — operator accepted the primary script.
            await RecordFeedbackAsync(jobId, FeedbackKind.AssetAccepted,
                FeedbackTargetTypes.Asset, $"primary:{primaryJob.Language}", reason: null, ct);

            // Kick the pipeline forward for the primary language (Translation → Voice → Video …).
            _dispatcher.DispatchNextStage(primaryJob.Id);

            // Trigger secondary languages if auto-trigger is enabled
            if (request.TriggerSecondaryLanguages)
            {
                await _orchestratorCore.TriggerSecondaryLanguagesAsync(jobId, ct);

                await _provenanceService.RecordSystemActionAsync(new ProvenanceEntry
                {
                    JobId = jobId,
                    Action = ProvenanceAction.SecondaryLanguageTriggered,
                    Description = "Secondary language pipelines triggered after primary approval"
                }, ct);

                return Ok(new
                {
                    message = "Primary script approved and locked. Secondary languages triggered.",
                    scriptLocked = true,
                    secondaryLanguagesTriggered = true
                });
            }

            return Ok(new
            {
                message = "Primary script approved and locked.",
                scriptLocked = true,
                secondaryLanguagesTriggered = false
            });
        }
        else
        {
            // Rejected — record feedback. The caller (UI) follows up with a regenerate-with-feedback
            // call which rewinds ScriptVersion and re-dispatches the Script stage.
            await _provenanceService.RecordHumanActionAsync(new ProvenanceEntry
            {
                JobId = jobId,
                LanguageJobId = primaryJob.Id,
                Language = primaryJob.Language,
                Action = ProvenanceAction.ContentRejected,
                Description = $"Primary language rejected: {request.RejectionNote ?? "No reason provided"}"
            }, ct);

            // FB.Wire — operator rejected. Feeds the AcceptRateJudge so future quality gates
            // on this language target can block bad content automatically.
            await RecordFeedbackAsync(jobId, FeedbackKind.AssetRejected,
                FeedbackTargetTypes.Asset, $"primary:{primaryJob.Language}", request.RejectionNote, ct);

            return Ok(new
            {
                message = "Primary language rejected. Please provide feedback for regeneration.",
                requiresFeedback = true
            });
        }
    }

    /// <summary>
    /// Trigger secondary languages manually (after primary is approved).
    /// </summary>
    [HttpPost("jobs/{jobId:guid}/trigger-secondary")]
    [ProducesResponseType(200)]
    [ProducesResponseType(400)]
    public async Task<IActionResult> TriggerSecondaryLanguages(Guid jobId, CancellationToken ct)
    {
        // Verify primary is approved
        if (!await _orchestratorCore.IsPrimaryLanguageApprovedAsync(jobId, ct))
        {
            return BadRequest(new { error = "Primary language must be approved before triggering secondary languages." });
        }

        await _orchestratorCore.TriggerSecondaryLanguagesAsync(jobId, ct);

        await _provenanceService.RecordHumanActionAsync(new ProvenanceEntry
        {
            JobId = jobId,
            Action = ProvenanceAction.SecondaryLanguageTriggered,
            Description = "Secondary language pipelines manually triggered"
        }, ct);

        return Ok(new { message = "Secondary language pipelines triggered." });
    }

    // ═══════════════════════════════════════════════════════════════════════════
    // UPLOAD APPROVAL
    // ═══════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Approve specific languages for YouTube upload.
    /// </summary>
    [HttpPost("jobs/{jobId:guid}/upload/approve")]
    [ProducesResponseType(200)]
    public async Task<IActionResult> ApproveForUpload(
        Guid jobId,
        [FromBody] ApproveUploadRequest request,
        CancellationToken ct)
    {
        var languageJobs = await _db.LanguageJobs
            .Where(lj => lj.JobId == jobId)
            .ToListAsync(ct);

        if (request.Languages != null && request.Languages.Count > 0)
        {
            languageJobs = languageJobs.Where(lj => request.Languages.Contains(lj.Language)).ToList();
        }

        var approvedCount = 0;
        foreach (var lj in languageJobs)
        {
            // Only approve if Review is complete
            if (lj.ReviewStatus != StageStatus.Completed)
            {
                _logger.LogWarning("Cannot approve upload - review not complete. LanguageJobId={LanguageJobId}", lj.Id);
                continue;
            }

            lj.IsApprovedForUpload = true;
            lj.UpdatedAt = DateTime.UtcNow;
            approvedCount++;

            await _provenanceService.RecordHumanActionAsync(new ProvenanceEntry
            {
                JobId = jobId,
                LanguageJobId = lj.Id,
                Language = lj.Language,
                Action = ProvenanceAction.UploadApproved,
                Description = "Upload approved for language"
            }, ct);

            // FB.Wire — upload approval = render-batch accept signal.
            await RecordFeedbackAsync(jobId, FeedbackKind.RenderApproved,
                FeedbackTargetTypes.RenderBatch, $"upload:{lj.Language}", reason: null, ct);

            // If immediate upload requested, trigger the upload stage
            if (request.ImmediateUpload)
            {
                await _orchestratorCore.ExecuteNextStageAsync(lj.Id, ct);
            }
        }

        await _db.SaveChangesAsync(ct);

        return Ok(new { 
            message = $"Approved {approvedCount} languages for upload.",
            approvedCount,
            immediateUpload = request.ImmediateUpload
        });
    }

    // ═══════════════════════════════════════════════════════════════════════════
    // STAGE APPROVAL (for stages that require it)
    // ═══════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Approve a specific stage to proceed.
    /// Used for stages that pause for human review.
    /// </summary>
    [HttpPost("jobs/{jobId:guid}/languages/{language}/stages/{stage}/approve")]
    [ProducesResponseType(200)]
    public async Task<IActionResult> ApproveStage(
        Guid jobId,
        Language language,
        PipelineStage stage,
        [FromBody] StageApprovalRequest request,
        CancellationToken ct)
    {
        var languageJob = await _db.LanguageJobs
            .FirstOrDefaultAsync(lj => lj.JobId == jobId && lj.Language == language, ct);

        if (languageJob == null)
            return NotFound(new { error = "Language job not found." });

        // Get current stage status
        var currentStatus = GetStageStatus(languageJob, stage);
        if (currentStatus != StageStatus.AwaitingEdit)
        {
            return BadRequest(new { error = $"Stage {stage} is not awaiting approval. Current status: {currentStatus}" });
        }

        if (request.Approved)
        {
            // Update stage status to Completed
            SetStageStatus(languageJob, stage, StageStatus.Completed);
            languageJob.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);

            await _provenanceService.RecordHumanActionAsync(new ProvenanceEntry
            {
                JobId = jobId,
                LanguageJobId = languageJob.Id,
                Language = language,
                Stage = stage,
                Action = ProvenanceAction.ContentApproved,
                Description = $"{stage} stage approved"
            }, ct);

            // FB.Wire — per-stage operator accept. TargetType = Scene so the
            // AcceptRateJudge tracks per-(stage,language) acceptance independently.
            await RecordFeedbackAsync(jobId, FeedbackKind.AssetAccepted,
                FeedbackTargetTypes.Scene, $"{stage}:{language}", reason: null, ct);

            // Trigger next stage
            await _orchestratorCore.ExecuteNextStageAsync(languageJob.Id, ct);

            return Ok(new { message = $"{stage} stage approved. Pipeline continuing." });
        }
        else
        {
            await _provenanceService.RecordHumanActionAsync(new ProvenanceEntry
            {
                JobId = jobId,
                LanguageJobId = languageJob.Id,
                Language = language,
                Stage = stage,
                Action = ProvenanceAction.ContentRejected,
                Description = $"{stage} stage rejected: {request.RejectionNote}"
            }, ct);

            // FB.Wire — per-stage operator reject.
            await RecordFeedbackAsync(jobId, FeedbackKind.AssetRejected,
                FeedbackTargetTypes.Scene, $"{stage}:{language}", request.RejectionNote, ct);

            return Ok(new { message = $"{stage} stage rejected. Please provide feedback for regeneration." });
        }
    }

    // ═══════════════════════════════════════════════════════════════════════════
    // QG.Wire — ADVISORY QUALITY-GATE PREVIEW (read-only, no enforcement)
    // ═══════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Run the platform quality gate against the rolling-window feedback aggregate
    /// for a given (stage, language) target. ADVISORY only — operator UI calls this
    /// before approving so it can surface "this asset class is below threshold;
    /// expect to reject" warnings. No DB writes, no pipeline side-effects.
    /// </summary>
    /// <remarks>
    /// targetType is the FB.0 target shape ("asset" / "render_batch" / "scene"). Default
    /// "asset" matches the primary-language approval path. targetKey is built from stage+lang
    /// to mirror what RecordFeedbackAsync writes; pass it explicitly if the caller wants to
    /// inspect a different target.
    /// </remarks>
    [HttpGet("jobs/{jobId:guid}/quality")]
    [ProducesResponseType(200)]
    public async Task<IActionResult> PreviewQualityGate(
        Guid jobId,
        [FromQuery] string targetType,
        [FromQuery] string targetKey,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(targetType) || string.IsNullOrWhiteSpace(targetKey))
            return BadRequest(new { error = "targetType and targetKey are required query params." });

        var request = new QualityGateRequest(jobId, targetType, targetKey, QualitySignals.Empty);
        var outcome = await _qualityGate.EvaluateAsync(request, ct);
        return Ok(outcome);
    }

    // ═══════════════════════════════════════════════════════════════════════════
    // HELPERS
    // ═══════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// FB.Wire — single chokepoint for emitting FeedbackEvents from approval flows.
    /// Failure to record feedback MUST NOT break the approval — we log and swallow.
    /// </summary>
    private async Task RecordFeedbackAsync(
        Guid jobId, FeedbackKind kind, string targetType, string targetKey,
        string? reason, CancellationToken ct)
    {
        try
        {
            var evt = new FeedbackEvent(
                EventId: Guid.NewGuid(),
                JobId: jobId,
                TargetType: targetType,
                TargetKey: targetKey,
                Kind: kind,
                Score: null,
                Reason: reason,
                Actor: User?.Identity?.Name ?? "operator:approval-controller",
                CreatedAtUtc: DateTime.UtcNow);
            await _feedback.RecordAsync(evt, ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex,
                "FB.Wire: failed to record feedback (kind={Kind}, target={TargetType}/{TargetKey}). Approval flow continues.",
                kind, targetType, targetKey);
        }
    }

    private static StageStatus GetStageStatus(SharedLibrary.Models.Database.LanguageJobEntity lj, PipelineStage stage)
    {
        return stage switch
        {
            PipelineStage.Script => lj.ScriptStatus,
            PipelineStage.Translation => lj.TranslationStatus,
            PipelineStage.Voice => lj.VoiceStatus,
            PipelineStage.Video => lj.VideoStatus,
            PipelineStage.Review => lj.ReviewStatus,
            PipelineStage.Upload => lj.UploadStatus,
            _ => StageStatus.Pending
        };
    }

    private static void SetStageStatus(SharedLibrary.Models.Database.LanguageJobEntity lj, PipelineStage stage, StageStatus status)
    {
        switch (stage)
        {
            case PipelineStage.Script:
                lj.ScriptStatus = status;
                break;
            case PipelineStage.Translation:
                lj.TranslationStatus = status;
                break;
            case PipelineStage.Voice:
                lj.VoiceStatus = status;
                break;
            case PipelineStage.Video:
                lj.VideoStatus = status;
                break;
            case PipelineStage.Review:
                lj.ReviewStatus = status;
                break;
            case PipelineStage.Upload:
                lj.UploadStatus = status;
                break;
        }
    }
}

/// <summary>
/// Request for primary language approval.
/// </summary>
public record PrimaryApprovalRequest
{
    /// <summary>Whether the content is approved.</summary>
    public bool Approved { get; init; }
    
    /// <summary>Note explaining rejection reason (if rejected).</summary>
    public string? RejectionNote { get; init; }
    
    /// <summary>
    /// Whether to auto-trigger secondary languages after approval.
    /// Default is false for explicit control.
    /// </summary>
    public bool TriggerSecondaryLanguages { get; init; } = false;
    
    /// <summary>Time spent reviewing in seconds.</summary>
    public int? ReviewDurationSeconds { get; init; }
}

/// <summary>
/// Request for stage approval.
/// </summary>
public record StageApprovalRequest
{
    public bool Approved { get; init; }
    public string? RejectionNote { get; init; }
}
