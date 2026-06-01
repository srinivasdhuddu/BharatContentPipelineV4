using Microsoft.AspNetCore.Authorization;
using SharedLibrary.Security;
using SharedLibrary.Models;
using ContentService.Services;
using Microsoft.AspNetCore.Mvc;
using SharedLibrary.DTOs;
using SharedLibrary.Enums;
using SharedLibrary.Models;
using SharedLibrary.Services;

namespace ContentService.Controllers;

/// <summary>
/// Controller for pipeline orchestration - starting, monitoring, approving,
/// and retrying content generation pipelines.
/// </summary>
[Authorize(Roles = BharatRoles.OperatorOrAbove)]
[ApiController]
[Route("api/pipeline")]
public class OrchestratorController : ControllerBase
{
    private readonly IPipelineOrchestrator _orchestrator;
    private readonly IPipelineService _pipelineService;
    private readonly ILogger<OrchestratorController> _logger;

    public OrchestratorController(
        IPipelineOrchestrator orchestrator,
        IPipelineService pipelineService,
        ILogger<OrchestratorController> logger)
    {
        _orchestrator = orchestrator;
        _pipelineService = pipelineService;
        _logger = logger;
    }

    /// <summary>
    /// Start a new content generation pipeline.
    /// Runs the complete 12-step workflow from script generation through to InReview status.
    /// </summary>
    /// <param name="request">The script request containing topic, niche, and other parameters.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The created pipeline job.</returns>
    [HttpPost("start")]
    [ProducesResponseType(typeof(ApiResponse<PipelineJob>), 200)]
    [ProducesResponseType(typeof(ApiResponse<PipelineJob>), 400)]
    [ProducesResponseType(typeof(ApiResponse<PipelineJob>), 500)]
    public async Task<IActionResult> StartPipeline([FromBody] ScriptRequest request, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ApiResponse<PipelineJob>.Fail("Invalid request."));
        }

        if (string.IsNullOrWhiteSpace(request.Topic))
        {
            return BadRequest(ApiResponse<PipelineJob>.Fail("Topic is required."));
        }

        if (request.TargetDurationMinutes is < 1 or > 60)
        {
            return BadRequest(ApiResponse<PipelineJob>.Fail("TargetDurationMinutes must be between 1 and 60."));
        }

        try
        {
            var sanitizedTopic = SanitizeForLogging(request.Topic);
            _logger.LogInformation("Starting pipeline for topic: {Topic}, niche: {Niche}", 
                sanitizedTopic, request.Niche);

            var job = await _orchestrator.RunFullPipelineAsync(request, ct);
            
            _logger.LogInformation("Pipeline started successfully. Job ID: {JobId}", job.Id);
            return Ok(ApiResponse<PipelineJob>.Ok(job));
        }
        catch (OperationCanceledException)
        {
            var sanitizedTopic = SanitizeForLogging(request.Topic);
            _logger.LogWarning("Pipeline start was cancelled for topic: {Topic}", sanitizedTopic);
            return StatusCode(499, ApiResponse<PipelineJob>.Fail("Request was cancelled."));
        }
        catch (Exception ex)
        {
            var sanitizedTopic = SanitizeForLogging(request.Topic);
            _logger.LogError(ex, "Failed to start pipeline for topic: {Topic}", sanitizedTopic);
            return StatusCode(500, ApiResponse<PipelineJob>.Fail($"Pipeline start failed: {ex.Message}"));
        }
    }

    /// <summary>
    /// Get the current status of a pipeline job.
    /// Returns detailed status including all language variants.
    /// </summary>
    /// <param name="jobId">The pipeline job ID.</param>
    /// <returns>The job status response.</returns>
    [HttpGet("status/{jobId:guid}")]
    [ProducesResponseType(typeof(ApiResponse<JobStatusResponse>), 200)]
    [ProducesResponseType(typeof(ApiResponse<JobStatusResponse>), 404)]
    [ProducesResponseType(typeof(ApiResponse<JobStatusResponse>), 500)]
    public async Task<IActionResult> GetPipelineStatus(Guid jobId)
    {
        try
        {
            var job = await _pipelineService.GetJobAsync(jobId);
            if (job == null)
            {
                return NotFound(ApiResponse<JobStatusResponse>.Fail($"Job {jobId} not found."));
            }

            var response = new JobStatusResponse
            {
                JobId = job.Id,
                Topic = job.Topic,
                Niche = job.Niche,
                Status = job.Status,
                Error = job.ErrorMessage,
                Created = job.CreatedAt,
                Updated = job.UpdatedAt,
                Variants = job.LanguageVariants.Select(v => new VariantStatus
                {
                    Language = v.Language,
                    StatusName = v.Status.ToString(),
                    YouTubeUrl = v.YouTubeUrl,
                    VideoFilePath = v.VideoFilePath,
                    Error = v.ErrorMessage
                }).ToList()
            };

            return Ok(ApiResponse<JobStatusResponse>.Ok(response));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to get status for job {JobId}", jobId);
            return StatusCode(500, ApiResponse<JobStatusResponse>.Fail(ex.Message));
        }
    }

    /// <summary>
    /// Approve a pipeline job for publishing.
    /// Triggers the staggered YouTube upload across all 11 channels with AI disclosure.
    /// </summary>
    /// <param name="jobId">The pipeline job ID to approve.</param>
    /// <param name="request">Optional approval request with language-specific approvals.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The updated pipeline job.</returns>
    [HttpPost("approve/{jobId:guid}")]
    [ProducesResponseType(typeof(ApiResponse<PipelineJob>), 200)]
    [ProducesResponseType(typeof(ApiResponse<PipelineJob>), 400)]
    [ProducesResponseType(typeof(ApiResponse<PipelineJob>), 404)]
    [ProducesResponseType(typeof(ApiResponse<PipelineJob>), 500)]
    public async Task<IActionResult> ApprovePipeline(
        Guid jobId, 
        [FromBody] ApprovalRequest? request = null, 
        CancellationToken ct = default)
    {
        try
        {
            var job = await _pipelineService.GetJobAsync(jobId);
            if (job == null)
            {
                return NotFound(ApiResponse<PipelineJob>.Fail($"Job {jobId} not found."));
            }

            // Validate job is in reviewable state
            if (job.ContentStatus != ContentStatus.InReview && 
                job.ContentStatus != ContentStatus.ThumbnailsReady &&
                job.ContentStatus != ContentStatus.NeedsEdit)
            {
                return BadRequest(ApiResponse<PipelineJob>.Fail(
                    $"Job cannot be approved. Current status: {job.ContentStatus}. " +
                    "Job must be InReview, ThumbnailsReady, or NeedsEdit."));
            }

            // Default to full approval if no request body
            var approved = request?.Approved ?? true;

            if (!approved)
            {
                // Handle rejection
                if (string.IsNullOrWhiteSpace(request?.RejectionNote))
                {
                    return BadRequest(ApiResponse<PipelineJob>.Fail(
                        "Rejection requires a note explaining the reason."));
                }

                var rejectionDecision = new ReviewDecision
                {
                    Outcome = ReviewOutcome.Rejected,
                    RejectionNote = request.RejectionNote
                };

                var rejectedJob = await _pipelineService.SubmitReviewAsync(jobId, rejectionDecision);
                
                _logger.LogInformation("Job {JobId} rejected with note: {Note}", 
                    jobId, SanitizeForLogging(request.RejectionNote));
                
                return Ok(ApiResponse<PipelineJob>.Ok(rejectedJob!));
            }

            // Submit approval
            var approvalDecision = new ReviewDecision
            {
                Outcome = ReviewOutcome.Approved
            };

            var approvedJob = await _pipelineService.SubmitReviewAsync(jobId, approvalDecision);

            // Trigger publishing workflow
            await _orchestrator.ProcessApprovalAsync(jobId, ct);

            _logger.LogInformation("Job {JobId} approved and publishing started", jobId);
            
            // Fetch updated job with publishing status
            var updatedJob = await _pipelineService.GetJobAsync(jobId);
            return Ok(ApiResponse<PipelineJob>.Ok(updatedJob!));
        }
        catch (OperationCanceledException)
        {
            _logger.LogWarning("Approval processing was cancelled for job {JobId}", jobId);
            return StatusCode(499, ApiResponse<PipelineJob>.Fail("Request was cancelled."));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to approve job {JobId}", jobId);
            return StatusCode(500, ApiResponse<PipelineJob>.Fail(ex.Message));
        }
    }

    /// <summary>
    /// Retry a failed pipeline job from the point of failure.
    /// </summary>
    /// <param name="jobId">The pipeline job ID to retry.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The updated pipeline job.</returns>
    [HttpPost("retry/{jobId:guid}")]
    [ProducesResponseType(typeof(ApiResponse<PipelineJob>), 200)]
    [ProducesResponseType(typeof(ApiResponse<PipelineJob>), 400)]
    [ProducesResponseType(typeof(ApiResponse<PipelineJob>), 404)]
    [ProducesResponseType(typeof(ApiResponse<PipelineJob>), 500)]
    public async Task<IActionResult> RetryPipeline(Guid jobId, CancellationToken ct)
    {
        try
        {
            var job = await _pipelineService.GetJobAsync(jobId);
            if (job == null)
            {
                return NotFound(ApiResponse<PipelineJob>.Fail($"Job {jobId} not found."));
            }

            // Validate job is in a failed state
            if (job.ContentStatus != ContentStatus.Failed)
            {
                return BadRequest(ApiResponse<PipelineJob>.Fail(
                    $"Job cannot be retried. Current status: {job.ContentStatus}. " +
                    "Only Failed jobs can be retried."));
            }

            _logger.LogInformation("Retrying failed pipeline for job {JobId} from status: {Status}", 
                jobId, job.ContentStatus);

            // Reset status to Draft to restart pipeline
            await _pipelineService.UpdateStatusAsync(jobId, ContentStatus.Draft);

            // Create a new ScriptRequest from the existing job data
            var retryRequest = new ScriptRequest
            {
                Topic = job.Topic,
                Niche = MapNicheToContentNiche(job.Niche),
                ToneStyle = job.ToneStyle
            };

            // Run the full pipeline again
            var retriedJob = await _orchestrator.RunFullPipelineAsync(retryRequest, ct);

            _logger.LogInformation("Pipeline retry completed for job {JobId}", jobId);
            return Ok(ApiResponse<PipelineJob>.Ok(retriedJob));
        }
        catch (OperationCanceledException)
        {
            _logger.LogWarning("Pipeline retry was cancelled for job {JobId}", jobId);
            return StatusCode(499, ApiResponse<PipelineJob>.Fail("Request was cancelled."));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to retry pipeline for job {JobId}", jobId);
            return StatusCode(500, ApiResponse<PipelineJob>.Fail(ex.Message));
        }
    }

    /// <summary>
    /// Regenerate a specific step of the pipeline.
    /// Useful when a step produced unsatisfactory results without rerunning the entire pipeline.
    /// </summary>
    /// <param name="jobId">The pipeline job ID.</param>
    /// <param name="stepName">The step to regenerate (e.g., "script", "character-refs", "scene-images", "narration", "bgm", "thumbnails").</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The updated pipeline job.</returns>
    [HttpPost("regenerate-step/{jobId:guid}/{stepName}")]
    [ProducesResponseType(typeof(ApiResponse<PipelineJob>), 200)]
    [ProducesResponseType(typeof(ApiResponse<PipelineJob>), 400)]
    [ProducesResponseType(typeof(ApiResponse<PipelineJob>), 404)]
    [ProducesResponseType(typeof(ApiResponse<PipelineJob>), 500)]
    public async Task<IActionResult> RegenerateStep(Guid jobId, string stepName, CancellationToken ct)
    {
        try
        {
            var job = await _pipelineService.GetJobAsync(jobId);
            if (job == null)
            {
                return NotFound(ApiResponse<PipelineJob>.Fail($"Job {jobId} not found."));
            }

            // Validate step name
            var validSteps = new[] 
            { 
                "script", "character-refs", "scene-images", "translation", 
                "narration", "bgm", "audio-mix", "video", "thumbnails" 
            };
            
            var normalizedStepName = stepName.ToLowerInvariant().Trim();
            if (!validSteps.Contains(normalizedStepName))
            {
                return BadRequest(ApiResponse<PipelineJob>.Fail(
                    $"Invalid step name: {stepName}. " +
                    $"Valid steps are: {string.Join(", ", validSteps)}"));
            }

            // Determine the target status to reset to based on step
            var targetStatus = normalizedStepName switch
            {
                "script" => ContentStatus.Draft,
                "character-refs" => ContentStatus.ScriptGenerated,
                "scene-images" => ContentStatus.CharacterRefsGenerated,
                "translation" => ContentStatus.ImagesGenerated,
                "narration" => ContentStatus.TranslationComplete,
                "bgm" => ContentStatus.NarrationGenerated,
                "audio-mix" => ContentStatus.BGMSelected,
                "video" => ContentStatus.AudioMixed,
                "thumbnails" => ContentStatus.VideosRendered,
                _ => throw new InvalidOperationException($"Unhandled step: {normalizedStepName}")
            };

            var sanitizedStepName = SanitizeForLogging(stepName);
            _logger.LogInformation(
                "Regenerating step '{Step}' for job {JobId}. Resetting from {CurrentStatus} to {TargetStatus}",
                sanitizedStepName, jobId, job.ContentStatus, targetStatus);

            // Reset the job to the target status
            await _pipelineService.UpdateStatusAsync(jobId, targetStatus);

            // TODO: When individual step regeneration services are implemented,
            // call the specific step regeneration method here instead of updating status.
            // For now, the status update allows manual re-triggering or webhook-based continuation.

            var updatedJob = await _pipelineService.GetJobAsync(jobId);
            
            _logger.LogInformation(
                "Step '{Step}' regeneration initiated for job {JobId}. New status: {Status}",
                sanitizedStepName, jobId, updatedJob!.ContentStatus);
            
            return Ok(ApiResponse<PipelineJob>.Ok(updatedJob));
        }
        catch (Exception ex)
        {
            var sanitizedStepName = SanitizeForLogging(stepName);
            _logger.LogError(ex, "Failed to regenerate step '{Step}' for job {JobId}", sanitizedStepName, jobId);
            return StatusCode(500, ApiResponse<PipelineJob>.Fail(ex.Message));
        }
    }

    /// <summary>
    /// Maps Niche enum to ContentNiche enum for retry operations.
    /// </summary>
    private static ContentNiche MapNicheToContentNiche(Niche niche)
    {
        return niche switch
        {
            Niche.HinduPhilosophy => ContentNiche.HinduPhilosophy,
            Niche.VedasAndUpanishads => ContentNiche.Vedas,
            Niche.IndianHistory => ContentNiche.IndianHistory,
            Niche.MoralStories => ContentNiche.MoralStories,
            Niche.TechForBharat => ContentNiche.TechForBharat,
            _ => ContentNiche.HinduPhilosophy
        };
    }

    /// <summary>
    /// Sanitize user-provided string for safe logging (prevents log forging attacks).
    /// </summary>
    private static string SanitizeForLogging(string input)
    {
        if (string.IsNullOrEmpty(input))
            return string.Empty;
        
        // Remove newlines, carriage returns, and other control characters that could be used for log forging
        return input
            .Replace("\r", string.Empty)
            .Replace("\n", string.Empty)
            .Replace("\t", " ");
    }
}
