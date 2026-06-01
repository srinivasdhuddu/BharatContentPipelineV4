using Microsoft.AspNetCore.Authorization;
using SharedLibrary.Security;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OrchestratorService.Data;
using OrchestratorService.Services;
using OrchestratorService.Services.Core;
using SharedLibrary.Constants;
using SharedLibrary.DTOs;
using SharedLibrary.Enums;
using SharedLibrary.Interfaces;
using SharedLibrary.Models;
using SharedLibrary.Models.Database;

namespace OrchestratorService.Controllers;

/// <summary>
/// Pipeline management controller - handles job creation, status, and pipeline control.
/// Follows: "Human decides ? System executes ? Human reviews only when needed"
/// </summary>
[Authorize(Roles = BharatRoles.OperatorOrAbove)]
[ApiController]
[Route("api/[controller]")]
public class PipelineController : ControllerBase
{
    private readonly PipelineDbContext _db;
    private readonly IPipelineOrchestratorCore _orchestratorCore;
    private readonly IVersioningService _versioningService;
    private readonly IProvenanceService _provenanceService;
    private readonly ICostTrackingService _costTrackingService;
    private readonly IExecutionDispatcher _dispatcher;
    private readonly IConfiguration _configuration;
    private readonly ILogger<PipelineController> _logger;

    public PipelineController(
        PipelineDbContext db,
        IPipelineOrchestratorCore orchestratorCore,
        IVersioningService versioningService,
        IProvenanceService provenanceService,
        ICostTrackingService costTrackingService,
        IExecutionDispatcher dispatcher,
        IConfiguration configuration,
        ILogger<PipelineController> logger)
    {
        _db = db;
        _orchestratorCore = orchestratorCore;
        _versioningService = versioningService;
        _provenanceService = provenanceService;
        _costTrackingService = costTrackingService;
        _dispatcher = dispatcher;
        _configuration = configuration;
        _logger = logger;
    }

    // ---------------------------------------------------------------------------
    // JOB MANAGEMENT
    // ---------------------------------------------------------------------------

    /// <summary>
    /// Create a new content pipeline job with primary language selection.
    /// Primary language is the source of truth - locked after approval.
    /// </summary>
    [HttpPost("jobs")]
    [ProducesResponseType(typeof(ApiResponse<CreateJobResponse>), 202)]
    public async Task<IActionResult> CreateJob([FromBody] CreatePipelineJobRequest request, CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return BadRequest(ApiResponse<CreateJobResponse>.Fail("Invalid request."));

        // Create the job
        var job = new PipelineJob
        {
            Topic = request.Topic,
            Niche = request.Niche,
            ToneStyle = request.ToneStyle ?? "Educational, engaging, respectful",
            Status = JobStatus.Pending,
            ContentStatus = ContentStatus.Draft,
            RenderModes = request.RenderMode.Normalize(),
            DurationMinutes = request.DurationMinutes ?? 6,
        };

        _db.Jobs.Add(job);
        await _db.SaveChangesAsync(ct);

        // Record provenance
        await _provenanceService.RecordSystemActionAsync(new ProvenanceEntry
        {
            JobId = job.Id,
            Action = ProvenanceAction.JobCreated,
            Description = $"Job created with topic: {request.Topic}, primary language: {request.PrimaryLanguage}, render mode: {job.RenderModes}"
        }, ct);

        // Start the primary language pipeline
        var languageJobId = await _orchestratorCore.StartPrimaryLanguagePipelineAsync(
            job.Id, request.PrimaryLanguage, ct);

        _logger.LogInformation("Job created. JobId={JobId}, PrimaryLanguage={PrimaryLanguage}", 
            job.Id, request.PrimaryLanguage);

        var response = new CreateJobResponse
        {
            JobId = job.Id,
            Topic = job.Topic,
            LanguageCount = 1, // Primary only at start
            Estimates = new DurationEstimate
            {
                DurationMinutes = request.DurationMinutes ?? 5,
                EstimatedWordCount = (request.DurationMinutes ?? 5) * 150,
                EstimatedSceneCount = (request.DurationMinutes ?? 5) * 2,
                EstimatedCostUsd = 0.50m,
                EstimatedProcessingMinutes = 10
            }
        };

        return Accepted(ApiResponse<CreateJobResponse>.Ok(response));
    }

    /// <summary>
    /// Get detailed job status with all language pipelines.
    /// Shows per-stage status, retry info, and outputs.
    /// </summary>
    [HttpGet("jobs/{jobId:guid}")]
    [ProducesResponseType(typeof(ApiResponse<JobDetailResponse>), 200)]
    [ProducesResponseType(404)]
    public async Task<IActionResult> GetJobDetail(Guid jobId, CancellationToken ct)
    {
        var job = await _db.Jobs
            .Include(j => j.Script)
            .Include(j => j.LanguageVariants)
            .FirstOrDefaultAsync(j => j.Id == jobId, ct);

        if (job == null)
            return NotFound(ApiResponse<JobDetailResponse>.Fail("Job not found."));

        // Get language jobs with full details including translations
        var languageJobs = await _db.LanguageJobs
            .Where(lj => lj.JobId == jobId)
            .Include(lj => lj.StageExecutions)
            .Include(lj => lj.CostEntries)
            .Include(lj => lj.Outputs)
            .Include(lj => lj.TranslationVersions)
            .ToListAsync(ct);

        // Get script version
        var scriptVersion = await _versioningService.GetActiveScriptVersionAsync(jobId, ct);

        // Get human involvement summary
        var humanSummary = await _provenanceService.GetHumanInvolvementSummaryAsync(jobId, ct);

        // Get cost summary
        var costSummary = await _costTrackingService.GetJobCostSummaryAsync(jobId, ct);

        // Determine primary language (the one with ScriptStatus != Skipped)
        var primaryLang = languageJobs.FirstOrDefault(lj => lj.ScriptStatus != StageStatus.Skipped)?.Language;

        var response = new JobDetailResponse
        {
            JobId = job.Id,
            Topic = job.Topic,
            Niche = job.Niche,
            ToneStyle = job.ToneStyle,
            Status = job.Status,
            ErrorMessage = job.ErrorMessage,
            CreatedAt = job.CreatedAt,
            UpdatedAt = job.UpdatedAt,
            PrimaryLanguage = primaryLang,
            Script = scriptVersion != null ? new ScriptDto
            {
                Id = scriptVersion.Id,
                Title = scriptVersion.Title,
                Description = scriptVersion.Description,
                NarrationText = scriptVersion.NarrationText,
                Tags = scriptVersion.Tags.Split(',', StringSplitOptions.RemoveEmptyEntries).ToList(),
                ThumbnailText = scriptVersion.ThumbnailText,
                WordCount = scriptVersion.WordCount,
                Version = scriptVersion.VersionNumber,
                IsEdited = scriptVersion.IsManualEdit
            } : null,
            LanguageJobs = languageJobs.Select(lj => MapToLanguageJobDto(lj)).ToList(),
            OverallProgressPercent = languageJobs.Count > 0 
                ? (int)languageJobs.Average(lj => lj.ProgressPercent) 
                : 0,
            TotalEstimatedCostUsd = costSummary.TotalCostUsd,
            TotalActualCostUsd = costSummary.TotalCostUsd,
            TotalHumanActions = humanSummary.TotalHumanActions
        };

        return Ok(ApiResponse<JobDetailResponse>.Ok(response));
    }

    /// <summary>
    /// List all jobs with pagination and filters.
    /// </summary>
    [HttpGet("jobs")]
    [ProducesResponseType(typeof(ApiResponse<List<JobDetailResponse>>), 200)]
    public async Task<IActionResult> ListJobs(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] JobStatus? status = null,
        CancellationToken ct = default)
    {
        var query = _db.Jobs.AsQueryable();
        
        if (status.HasValue)
            query = query.Where(j => j.Status == status.Value);

        var jobs = await query
            .OrderByDescending(j => j.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        var responses = new List<JobDetailResponse>();
        foreach (var job in jobs)
        {
            var languageJobs = await _db.LanguageJobs
                .Where(lj => lj.JobId == job.Id)
                .ToListAsync(ct);

            responses.Add(new JobDetailResponse
            {
                JobId = job.Id,
                Topic = job.Topic,
                Niche = job.Niche,
                Status = job.Status,
                CreatedAt = job.CreatedAt,
                UpdatedAt = job.UpdatedAt,
                OverallProgressPercent = languageJobs.Count > 0 
                    ? (int)languageJobs.Average(lj => lj.ProgressPercent) 
                    : 0
            });
        }

        return Ok(ApiResponse<List<JobDetailResponse>>.Ok(responses));
    }

    // ---------------------------------------------------------------------------
    // PIPELINE CONTROL
    // ---------------------------------------------------------------------------

    /// <summary>
    /// Resume a paused or failed job from its current state.
    /// </summary>
    [HttpPost("jobs/{jobId:guid}/resume")]
    [ProducesResponseType(200)]
    public async Task<IActionResult> ResumeJob(Guid jobId, CancellationToken ct)
    {
        await _orchestratorCore.ResumeJobAsync(jobId, ct);
        return Ok(new { message = "Job resumed successfully." });
    }

    /// <summary>
    /// Retry a specific stage for a language.
    /// </summary>
    [HttpPost("jobs/{jobId:guid}/languages/{language}/stages/{stage}/retry")]
    [ProducesResponseType(200)]
    public async Task<IActionResult> RetryStage(
        Guid jobId, 
        Language language, 
        PipelineStage stage,
        CancellationToken ct)
    {
        var languageJob = await _db.LanguageJobs
            .FirstOrDefaultAsync(lj => lj.JobId == jobId && lj.Language == language, ct);

        if (languageJob == null)
            return NotFound(new { error = "Language job not found." });

        await _orchestratorCore.RetryStageAsync(languageJob.Id, stage, ct);

        // Record provenance
        await _provenanceService.RecordHumanActionAsync(new ProvenanceEntry
        {
            JobId = jobId,
            LanguageJobId = languageJob.Id,
            Language = language,
            Stage = stage,
            Action = ProvenanceAction.ManualRetryTriggered,
            Description = $"Manual retry triggered for {stage} stage"
        }, ct);

        return Ok(new { message = $"Retry triggered for {stage} stage." });
    }

    /// <summary>
    /// Force dispatch the next stage for a language job.
    /// Use this to manually trigger processing for a pending stage.
    /// </summary>
    [HttpPost("language-jobs/{languageJobId:guid}/dispatch")]
    [ProducesResponseType(200)]
    public async Task<IActionResult> DispatchLanguageJob(Guid languageJobId, CancellationToken ct)
    {
        var languageJob = await _db.LanguageJobs
            .FirstOrDefaultAsync(lj => lj.Id == languageJobId, ct);

        if (languageJob == null)
            return NotFound(new { error = "Language job not found." });

        _logger.LogInformation("Manual dispatch triggered. LanguageJobId={LanguageJobId}, Language={Language}", 
            languageJobId, languageJob.Language);

        _dispatcher.DispatchNextStage(languageJobId);

        return Ok(new { message = "Dispatch triggered." });
    }

    /// <summary>
    /// Manually trigger the next pending secondary language to start processing.
    /// Useful when the pipeline gets stuck or to resume after maintenance.
    /// </summary>
    [HttpPost("jobs/{jobId:guid}/trigger-next-language")]
    [ProducesResponseType(200)]
    [ProducesResponseType(404)]
    public async Task<IActionResult> TriggerNextLanguage(Guid jobId, CancellationToken ct)
    {
        var job = await _db.Jobs.FirstOrDefaultAsync(j => j.Id == jobId, ct);
        if (job == null)
            return NotFound(new { error = "Job not found." });

        _logger.LogInformation("Manual trigger for next pending language. JobId={JobId}", jobId);
        
        _dispatcher.DispatchNextPendingLanguage(jobId);

        return Ok(new { message = "Next pending language dispatch triggered." });
    }

    // ---------------------------------------------------------------------------
    // UPLOAD MANAGEMENT
    // ---------------------------------------------------------------------------

    /// <summary>
    /// Set auto-upload preference for a specific language.
    /// When false, user will manually upload and provide YouTube URL.
    /// Validates channel configuration before enabling automatic mode.
    /// </summary>
    [HttpPatch("jobs/{jobId:guid}/languages/{language}/auto-upload")]
    [ProducesResponseType(typeof(ApiResponse<SetAutoUploadResponse>), 200)]
    [ProducesResponseType(404)]
    [ProducesResponseType(400)]
    public async Task<IActionResult> SetAutoUpload(
        Guid jobId, 
        Language language,
        [FromBody] SetAutoUploadRequest request,
        CancellationToken ct)
    {
        var languageJob = await _db.LanguageJobs
            .FirstOrDefaultAsync(lj => lj.JobId == jobId && lj.Language == language, ct);

        if (languageJob == null)
            return NotFound(ApiResponse<SetAutoUploadResponse>.Fail("Language job not found."));

        // Check channel configuration if enabling automatic upload
        var channelName = YouTubeChannelConstants.GetChannelName(language);
        var (isConfigured, missingFields) = YouTubeChannelConstants.CheckChannelConfig(language, _configuration);
        
        if (request.AutoUpload && !isConfigured)
        {
            // Return error with details about what's missing
            var requiredEnvVars = YouTubeChannelConstants.GetRequiredEnvVars(language);
            _logger.LogWarning("Cannot enable automatic upload - channel not configured. Language={Language}, MissingFields={MissingFields}",
                language, string.Join(", ", missingFields));
            
            return BadRequest(ApiResponse<SetAutoUploadResponse>.Ok(new SetAutoUploadResponse
            {
                AutoUpload = false, // Don't change it
                Message = $"Cannot enable automatic upload for {channelName}. Missing configuration.",
                ChannelConfigured = false,
                ChannelName = channelName,
                MissingConfig = missingFields
            }));
        }

        languageJob.AutoUpload = request.AutoUpload;
        languageJob.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);

        _logger.LogInformation("Auto-upload preference changed. JobId={JobId}, Language={Language}, AutoUpload={AutoUpload}",
            jobId, language, request.AutoUpload);

        await _provenanceService.RecordHumanActionAsync(new ProvenanceEntry
        {
            JobId = jobId,
            LanguageJobId = languageJob.Id,
            Language = language,
            Action = ProvenanceAction.SettingsChanged,
            Description = $"Auto-upload preference changed to: {(request.AutoUpload ? "Automatic" : "Manual")}"
        }, ct);

        return Ok(ApiResponse<SetAutoUploadResponse>.Ok(new SetAutoUploadResponse
        { 
            AutoUpload = request.AutoUpload,
            Message = $"Auto-upload set to {(request.AutoUpload ? "automatic" : "manual")}.",
            ChannelConfigured = isConfigured,
            ChannelName = channelName,
            MissingConfig = isConfigured ? null : missingFields
        }));
    }

    /// <summary>
    /// Get channel configuration status for a language.
    /// Returns whether automatic upload is possible.
    /// </summary>
    [HttpGet("jobs/{jobId:guid}/languages/{language}/channel-config")]
    [ProducesResponseType(typeof(ApiResponse<ChannelConfigStatus>), 200)]
    [ProducesResponseType(404)]
    public async Task<IActionResult> GetChannelConfig(
        Guid jobId, 
        Language language,
        CancellationToken ct)
    {
        var languageJob = await _db.LanguageJobs
            .FirstOrDefaultAsync(lj => lj.JobId == jobId && lj.Language == language, ct);

        if (languageJob == null)
            return NotFound(ApiResponse<ChannelConfigStatus>.Fail("Language job not found."));

        var channelEntry = YouTubeChannelConstants.Channels.GetValueOrDefault(language);
        var (isConfigured, missingFields) = YouTubeChannelConstants.CheckChannelConfig(language, _configuration);
        
        var langCode = channelEntry?.LanguageCode ?? language.ToString().ToLowerInvariant();
        var channelId = _configuration.GetValue<string>($"{YouTubeChannelConstants.EnvVarPrefix}{langCode.ToUpperInvariant()}_CHANNEL_ID");
        var hasToken = !string.IsNullOrEmpty(_configuration.GetValue<string>($"{YouTubeChannelConstants.EnvVarPrefix}{langCode.ToUpperInvariant()}_REFRESH_TOKEN"));
        
        return Ok(ApiResponse<ChannelConfigStatus>.Ok(new ChannelConfigStatus
        {
            Language = langCode,
            LanguageName = language.ToString(),
            IsConfigured = isConfigured,
            ChannelId = isConfigured ? channelId : null, // Only show if configured
            ChannelName = YouTubeChannelConstants.GetChannelName(language),
            HasOAuthToken = hasToken,
            MissingFields = missingFields
        }));
    }

    /// <summary>
    /// Save YouTube URL after manual upload.
    /// This marks the upload as complete and starts content policy monitoring.
    /// </summary>
    [HttpPost("jobs/{jobId:guid}/languages/{language}/manual-upload")]
    [ProducesResponseType(typeof(ApiResponse<SaveManualUploadResponse>), 200)]
    [ProducesResponseType(404)]
    [ProducesResponseType(400)]
    public async Task<IActionResult> SaveManualUpload(
        Guid jobId, 
        Language language,
        [FromBody] SaveManualUploadRequest request,
        CancellationToken ct)
    {
        var languageJob = await _db.LanguageJobs
            .FirstOrDefaultAsync(lj => lj.JobId == jobId && lj.Language == language, ct);

        if (languageJob == null)
            return NotFound(ApiResponse<SaveManualUploadResponse>.Fail("Language job not found."));

        // Validate the URL
        if (string.IsNullOrWhiteSpace(request.YouTubeUrl))
            return BadRequest(ApiResponse<SaveManualUploadResponse>.Fail("YouTube URL is required."));

        // Extract video ID from URL
        var videoId = ExtractYouTubeVideoId(request.YouTubeUrl);
        if (string.IsNullOrEmpty(videoId))
            return BadRequest(ApiResponse<SaveManualUploadResponse>.Fail("Invalid YouTube URL. Please provide a valid YouTube video URL."));

        // Update the language job
        languageJob.YouTubeUrl = request.YouTubeUrl;
        languageJob.YouTubeVideoId = videoId;
        languageJob.UploadStatus = StageStatus.Completed;
        languageJob.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);

        _logger.LogInformation("Manual upload URL saved. JobId={JobId}, Language={Language}, VideoId={VideoId}",
            jobId, language, videoId);

        // Record provenance
        await _provenanceService.RecordHumanActionAsync(new ProvenanceEntry
        {
            JobId = jobId,
            LanguageJobId = languageJob.Id,
            Language = language,
            Stage = PipelineStage.Upload,
            Action = ProvenanceAction.UploadApproved,
            Description = $"Manual upload completed. YouTube video ID: {videoId}"
        }, ct);

        // TODO: Schedule content policy monitoring (2 checks over 2 days)
        // For now, we'll return a placeholder
        var response = new SaveManualUploadResponse
        {
            YouTubeUrl = request.YouTubeUrl,
            YouTubeVideoId = videoId,
            MonitoringStatus = "Scheduled",
            NextPolicyCheckAt = DateTime.UtcNow.AddDays(1)
        };

        return Ok(ApiResponse<SaveManualUploadResponse>.Ok(response));
    }

    /// <summary>
    /// Trigger automatic upload for all approved languages that have AutoUpload=true.
    /// </summary>
    [HttpPost("jobs/{jobId:guid}/trigger-upload")]
    [ProducesResponseType(200)]
    [ProducesResponseType(404)]
    public async Task<IActionResult> TriggerUpload(
        Guid jobId, 
        [FromBody] TriggerUploadRequest? request,
        CancellationToken ct)
    {
        var job = await _db.Jobs.FirstOrDefaultAsync(j => j.Id == jobId, ct);
        if (job == null)
            return NotFound(ApiResponse<object>.Fail("Job not found."));

        // Find languages ready for upload
        var query = _db.LanguageJobs.Where(lj => 
            lj.JobId == jobId &&
            lj.VideoStatus == StageStatus.Completed &&
            lj.ReviewStatus == StageStatus.Completed &&
            lj.UploadStatus == StageStatus.Pending &&
            lj.IsApprovedForUpload &&
            lj.AutoUpload);

        if (request?.Languages != null && request.Languages.Count > 0)
        {
            query = query.Where(lj => request.Languages.Contains(lj.Language));
        }

        var languagesToUpload = await query.ToListAsync(ct);

        if (languagesToUpload.Count == 0)
        {
            return Ok(ApiResponse<object>.Ok(new 
            { 
                message = "No languages ready for automatic upload.",
                languagesTriggered = 0
            }));
        }

        // Dispatch upload for each language
        foreach (var lj in languagesToUpload)
        {
            _logger.LogInformation("Triggering upload for language. JobId={JobId}, Language={Language}", jobId, lj.Language);
            _dispatcher.DispatchNextStage(lj.Id);
        }

        return Ok(ApiResponse<object>.Ok(new 
        { 
            message = $"Upload triggered for {languagesToUpload.Count} language(s).",
            languagesTriggered = languagesToUpload.Count,
            languages = languagesToUpload.Select(lj => lj.Language.ToString()).ToList()
        }));
    }

    /// <summary>
    /// Get upload status for all languages in a job.
    /// </summary>
    [HttpGet("jobs/{jobId:guid}/upload-status")]
    [ProducesResponseType(200)]
    [ProducesResponseType(404)]
    public async Task<IActionResult> GetUploadStatus(Guid jobId, CancellationToken ct)
    {
        var languageJobs = await _db.LanguageJobs
            .Where(lj => lj.JobId == jobId)
            .Select(lj => new
            {
                lj.Language,
                LanguageName = lj.Language.ToString(),
                lj.VideoStatus,
                lj.ReviewStatus,
                lj.UploadStatus,
                lj.AutoUpload,
                lj.IsApprovedForUpload,
                lj.YouTubeUrl,
                lj.YouTubeVideoId,
                ReadyForUpload = lj.VideoStatus == StageStatus.Completed && 
                                 lj.ReviewStatus == StageStatus.Completed && 
                                 lj.UploadStatus == StageStatus.Pending &&
                                 lj.IsApprovedForUpload
            })
            .ToListAsync(ct);

        if (languageJobs.Count == 0)
            return NotFound(ApiResponse<object>.Fail("No language jobs found for this job."));

        return Ok(ApiResponse<object>.Ok(new
        {
            jobId,
            languages = languageJobs,
            summary = new
            {
                total = languageJobs.Count,
                readyForUpload = languageJobs.Count(l => l.ReadyForUpload),
                uploaded = languageJobs.Count(l => l.UploadStatus == StageStatus.Completed),
                autoUploadEnabled = languageJobs.Count(l => l.AutoUpload),
                manualUpload = languageJobs.Count(l => !l.AutoUpload)
            }
        }));
    }

    // ---------------------------------------------------------------------------
    // HELPERS
    // ---------------------------------------------------------------------------

    /// <summary>
    /// Extract YouTube video ID from various URL formats.
    /// </summary>
    private static string? ExtractYouTubeVideoId(string url)
    {
        if (string.IsNullOrWhiteSpace(url))
            return null;

        // Handle various YouTube URL formats
        var patterns = new[]
        {
            @"(?:youtube\.com\/watch\?v=|youtu\.be\/|youtube\.com\/embed\/|youtube\.com\/v\/)([a-zA-Z0-9_-]{11})",
            @"^([a-zA-Z0-9_-]{11})$" // Just the video ID
        };

        foreach (var pattern in patterns)
        {
            var match = System.Text.RegularExpressions.Regex.Match(url, pattern);
            if (match.Success)
                return match.Groups[1].Value;
        }

        return null;
    }

    private static LanguageJobDto MapToLanguageJobDto(LanguageJobEntity lj)
    {
        // Get active output if exists
        var output = lj.Outputs?.FirstOrDefault(o => o.IsActive);
        
        return new LanguageJobDto
        {
            Id = lj.Id,
            JobId = lj.JobId,
            Language = lj.Language,
            LanguageCode = lj.LanguageCode,
            LanguageName = lj.Language.ToString(),
            Script = new StageStatusDto
            {
                Status = lj.ScriptStatus,
                StatusName = lj.ScriptStatus.ToString(),
                RetryCount = lj.ScriptStatus == StageStatus.Retrying ? lj.CurrentStageRetryCount : 0,
                MaxRetries = lj.MaxRetriesPerStage,
                ErrorMessage = lj.CurrentRetryStage == "Script" ? lj.LastErrorMessage : null,
                NextRetryAt = lj.CurrentRetryStage == "Script" ? lj.NextRetryAt : null
            },
            Translation = new StageStatusDto
            {
                Status = lj.TranslationStatus,
                StatusName = lj.TranslationStatus.ToString(),
                RetryCount = lj.TranslationStatus == StageStatus.Retrying ? lj.CurrentStageRetryCount : 0,
                MaxRetries = lj.MaxRetriesPerStage,
                ErrorMessage = lj.CurrentRetryStage == "Translation" ? lj.LastErrorMessage : null,
                NextRetryAt = lj.CurrentRetryStage == "Translation" ? lj.NextRetryAt : null
            },
            Voice = new StageStatusDto
            {
                Status = lj.VoiceStatus,
                StatusName = lj.VoiceStatus.ToString(),
                RetryCount = lj.VoiceStatus == StageStatus.Retrying ? lj.CurrentStageRetryCount : 0,
                MaxRetries = lj.MaxRetriesPerStage,
                ErrorMessage = lj.CurrentRetryStage == "Voice" ? lj.LastErrorMessage : null,
                NextRetryAt = lj.CurrentRetryStage == "Voice" ? lj.NextRetryAt : null
            },
            Video = new StageStatusDto
            {
                Status = lj.VideoStatus,
                StatusName = lj.VideoStatus.ToString(),
                RetryCount = lj.VideoStatus == StageStatus.Retrying ? lj.CurrentStageRetryCount : 0,
                MaxRetries = lj.MaxRetriesPerStage,
                ErrorMessage = lj.CurrentRetryStage == "Video" ? lj.LastErrorMessage : null,
                NextRetryAt = lj.CurrentRetryStage == "Video" ? lj.NextRetryAt : null
            },
            Review = new StageStatusDto
            {
                Status = lj.ReviewStatus,
                StatusName = lj.ReviewStatus.ToString(),
                RetryCount = lj.ReviewStatus == StageStatus.Retrying ? lj.CurrentStageRetryCount : 0,
                MaxRetries = lj.MaxRetriesPerStage,
                ErrorMessage = lj.CurrentRetryStage == "Review" ? lj.LastErrorMessage : null,
                NextRetryAt = lj.CurrentRetryStage == "Review" ? lj.NextRetryAt : null
            },
            Upload = new StageStatusDto
            {
                Status = lj.UploadStatus,
                StatusName = lj.UploadStatus.ToString(),
                RetryCount = lj.UploadStatus == StageStatus.Retrying ? lj.CurrentStageRetryCount : 0,
                MaxRetries = lj.MaxRetriesPerStage,
                ErrorMessage = lj.CurrentRetryStage == "Upload" ? lj.LastErrorMessage : null,
                NextRetryAt = lj.CurrentRetryStage == "Upload" ? lj.NextRetryAt : null
            },
            Outputs = new OutputsAvailability
            {
                HasTitle = !string.IsNullOrEmpty(output?.Title),
                HasDescription = !string.IsNullOrEmpty(output?.Description),
                HasNarration = output?.HasNarration ?? false,
                HasTags = !string.IsNullOrEmpty(output?.Tags),
                HasVoiceAudio = !string.IsNullOrEmpty(output?.VoiceFilePath),
                HasVideo = !string.IsNullOrEmpty(output?.VideoFilePath),
                HasThumbnail = !string.IsNullOrEmpty(output?.ThumbnailFilePath),
                VoiceAudioUrl = output?.VoiceUrl,
                VideoUrl = output?.VideoUrl,
                ThumbnailUrl = output?.ThumbnailUrl,
                VoiceDurationSec = output?.VoiceDurationSeconds,
                VideoDurationSec = output?.VideoDurationSeconds
            },
            // Include translation content for non-English languages
            TranslatedContent = GetTranslatedContent(lj),
            ProgressPercent = lj.ProgressPercent,
            HasFailures = lj.HasFailures,
            IsComplete = lj.IsComplete,
            IsProcessing = lj.IsProcessing,
            AutoUpload = lj.AutoUpload,
            IsApproved = lj.IsApprovedForUpload,
            YouTubeUrl = lj.YouTubeUrl
        };
    }

    private static TranslatedContentDto? GetTranslatedContent(LanguageJobEntity lj)
    {
        // Only return translation content for non-English languages
        if (lj.Language == Language.English)
            return null;
        
        // Get the active translation version
        var translation = lj.TranslationVersions?.FirstOrDefault(t => t.IsActive);
        if (translation == null)
            return null;
        
        return new TranslatedContentDto
        {
            Title = translation.TranslatedTitle ?? "",
            Description = translation.TranslatedDescription ?? "",
            NarrationText = translation.TranslatedNarration ?? "",
            Tags = translation.TranslatedTags?.Split(',', StringSplitOptions.RemoveEmptyEntries).ToList() ?? new List<string>(),
            ThumbnailText = translation.TranslatedThumbnailText,
            Version = translation.VersionNumber
        };
    }
}

/// <summary>
/// Request to create a new pipeline job.
/// </summary>
public record CreatePipelineJobRequest
{
    /// <summary>Content topic to generate video about.</summary>
    public required string Topic { get; init; }
    
    /// <summary>Content niche category.</summary>
    public Niche Niche { get; init; }
    
    /// <summary>Tone and style for content generation.</summary>
    public string? ToneStyle { get; init; }
    
    /// <summary>Primary language - SOURCE OF TRUTH.</summary>
    public Language PrimaryLanguage { get; init; } = Language.Telugu;
    
    /// <summary>Target duration in minutes.</summary>
    public int? DurationMinutes { get; init; } = 5;

    /// <summary>
    /// V3.1 — Render pipeline selector ([Flags]).
    /// 0 = Slideshow (default, back-compat), 1 = Parallax2_5D, 7 = full cinematic stack.
    /// </summary>
    public RenderMode RenderMode { get; init; } = RenderMode.Slideshow;

    /// <summary>V3.1 — Optional style-lock hints forwarded to StyleService when cinematic.</summary>
    public StyleHintDto? StyleHint { get; init; }
}

/// <summary>Optional style-lock hints for V3.1 cinematic rendering.</summary>
public record StyleHintDto
{
    public string? ArtStyle { get; init; }
    public string? ColorPalette { get; init; }
    public string? TextureStyle { get; init; }
}
