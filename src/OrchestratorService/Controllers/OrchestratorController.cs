using Microsoft.AspNetCore.Authorization;
using SharedLibrary.Security;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OrchestratorService.Data;
using OrchestratorService.Services;
using SharedLibrary.DTOs;
using SharedLibrary.Enums;
using SharedLibrary.Interfaces;
using SharedLibrary.Models;

namespace OrchestratorService.Controllers;

[Authorize(Roles = BharatRoles.OperatorOrAbove)]
[ApiController]
[Route("api/[controller]")]
public class OrchestratorController : ControllerBase
{
    private readonly IPipelineOrchestrator _orchestrator;
    private readonly PipelineDbContext _db;
    private readonly IExecutionDispatcher _dispatcher;
    private readonly ILogger<OrchestratorController> _logger;

    public OrchestratorController(IPipelineOrchestrator orchestrator,
        PipelineDbContext db,
        IExecutionDispatcher dispatcher,
        ILogger<OrchestratorController> logger)
    {
        _orchestrator = orchestrator;
        _db = db;
        _dispatcher = dispatcher;
        _logger       = logger;
    }

    /// <summary>
    /// Start a new content pipeline job.
    /// Supply your topic and niche — 11 language videos will be produced automatically.
    /// </summary>
    [HttpPost("jobs")]
    [ProducesResponseType(typeof(ApiResponse<Guid>), 202)]
    public async Task<IActionResult> CreateJob([FromBody] CreateJobRequest request, CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return BadRequest(ApiResponse<Guid>.Fail("Invalid request."));

        var jobId = await _orchestrator.StartJobAsync(request, ct);
        return Accepted(ApiResponse<Guid>.Ok(jobId));
    }

    /// <summary>Get the full status of a pipeline job including all 11 language variants.</summary>
    [HttpGet("jobs/{jobId:guid}")]
    [ProducesResponseType(typeof(ApiResponse<JobStatusResponse>), 200)]
    [ProducesResponseType(404)]
    public async Task<IActionResult> GetJob(Guid jobId, CancellationToken ct)
    {
        var status = await _orchestrator.GetStatusAsync(jobId, ct);
        if (status is null) return NotFound();
        return Ok(ApiResponse<JobStatusResponse>.Ok(status));
    }

    /// <summary>List all pipeline jobs, most recent first.</summary>
    [HttpGet("jobs")]
    [ProducesResponseType(typeof(ApiResponse<List<JobStatusResponse>>), 200)]
    public async Task<IActionResult> ListJobs([FromQuery] int page = 1,
        [FromQuery] int pageSize = 20, CancellationToken ct = default)
    {
        var jobs = await _orchestrator.ListJobsAsync(page, pageSize, ct);
        return Ok(ApiResponse<List<JobStatusResponse>>.Ok(jobs));
    }

    /// <summary>
    /// Submit a review decision (approve/reject/request-changes) for a job.
    /// Only applies to language variants that have completed video generation.
    /// </summary>
    [HttpPost("jobs/{jobId:guid}/review")]
    [ProducesResponseType(200)]
    [ProducesResponseType(400)]
    [ProducesResponseType(404)]
    public async Task<IActionResult> SubmitReview(Guid jobId, [FromBody] SubmitReviewRequest request,
        CancellationToken ct)
    {
        try
        {
            _logger.LogInformation("Review submitted for job {JobId}: {Decision}", jobId, request.Decision);
            
            var job = await _db.Jobs.FirstOrDefaultAsync(j => j.Id == jobId, ct);
                
            if (job == null)
                return NotFound(new { error = "Job not found" });

            // Only get language jobs that have VIDEO COMPLETED and are pending review
            // Do NOT apply review to languages that haven't generated video yet
            var languageJobs = await _db.LanguageJobs
                .Where(lj => lj.JobId == jobId && 
                            lj.VideoStatus == StageStatus.Completed &&
                            !lj.IsApprovedForUpload)
                .ToListAsync(ct);

            if (languageJobs.Count == 0)
            {
                return BadRequest(new { error = "No language variants are ready for review. Videos must be generated first." });
            }

            var updatedCount = 0;
            foreach (var lj in languageJobs)
            {
                switch (request.Decision?.ToLowerInvariant())
                {
                    case "approve":
                        lj.ReviewStatus = StageStatus.Completed;
                        lj.IsApprovedForUpload = true;
                        break;
                    case "reject":
                        lj.ReviewStatus = StageStatus.Failed;
                        lj.IsApprovedForUpload = false;
                        lj.LastErrorMessage = request.Note ?? "Rejected by reviewer";
                        break;
                    case "request-changes":
                        lj.ReviewStatus = StageStatus.AwaitingEdit;
                        lj.IsApprovedForUpload = false;
                        lj.LastErrorMessage = request.Note ?? "Changes requested";
                        break;
                    default:
                        return BadRequest(new { error = "Invalid decision. Use 'approve', 'reject', or 'request-changes'" });
                }
                lj.UpdatedAt = DateTime.UtcNow;
                updatedCount++;
            }
            
            job.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);
            
            _logger.LogInformation("Review decision '{Decision}' applied to {Count} language(s) for job {JobId}", 
                request.Decision, updatedCount, jobId);
            
            // After approval, trigger the next pending language to start processing
            if (request.Decision?.ToLowerInvariant() == "approve")
            {
                _logger.LogInformation("Triggering next pending language after review approval. JobId={JobId}", jobId);
                _dispatcher.DispatchNextPendingLanguage(jobId);
            }
            
            return Ok(new { message = $"Review decision '{request.Decision}' applied to {updatedCount} language variant(s)" });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error submitting review for job {JobId}", jobId);
            return BadRequest(new { error = ex.Message });
        }
    }

    /// <summary>
    /// Approve or reject videos for YouTube upload.
    /// Set Approved=true to trigger upload to all 11 channels.
    /// Optionally specify Languages to approve/reject only specific variants.
    /// </summary>
    [HttpPost("jobs/{jobId:guid}/approve")]
    [ProducesResponseType(200)]
    [ProducesResponseType(400)]
    [ProducesResponseType(404)]
    public async Task<IActionResult> Approve(Guid jobId, [FromBody] ApprovalRequest request,
        CancellationToken ct)
    {
        try
        {
            await _orchestrator.ApproveAsync(jobId, request, ct);
            var msg = request.Approved
                ? "Job approved. YouTube upload has been queued."
                : "Job rejected.";
            return Ok(new { message = msg });
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    /// <summary>
    /// Format file size in human-readable format.
    /// </summary>
    private static string FormatFileSize(long bytes)
    {
        string[] suffixes = { "B", "KB", "MB", "GB" };
        int i = 0;
        double size = bytes;
        while (size >= 1024 && i < suffixes.Length - 1)
        {
            size /= 1024;
            i++;
        }
        return $"{size:F1} {suffixes[i]}";
    }

    /// <summary>
    /// Get jobs pending review - jobs with Video complete but NOT yet approved for upload.
    /// </summary>
    [HttpGet("review-queue")]
    [ProducesResponseType(typeof(ApiResponse<List<ReviewJob>>), 200)]
    public async Task<IActionResult> GetReviewQueue(CancellationToken ct)
    {
        // Get language jobs that need review:
        // - Video is complete
        // - NOT approved for upload yet
        // - Review status is Pending, AwaitingEdit, or Processing (not Completed for approved items)
        var languageJobs = await _db.LanguageJobs
            .Include(lj => lj.Job)
            .Include(lj => lj.Outputs.Where(o => o.IsActive))
            .Where(lj => lj.VideoStatus == StageStatus.Completed &&
                        !lj.IsApprovedForUpload &&  // Exclude already approved
                        (lj.ReviewStatus == StageStatus.AwaitingEdit ||
                         lj.ReviewStatus == StageStatus.Processing ||
                         lj.ReviewStatus == StageStatus.Pending))
            .OrderByDescending(lj => lj.UpdatedAt)
            .Take(50)
            .ToListAsync(ct);

        var reviewJobs = languageJobs
            .GroupBy(lj => lj.JobId)
            .Select(g => {
                var job = g.First().Job;
                var submittedAt = g.Max(lj => lj.UpdatedAt);
                return new ReviewJob
                {
                    JobId = job?.Id ?? Guid.Empty,
                    Topic = job?.Topic ?? "",
                    Niche = job?.Niche.ToString() ?? "",
                    Description = "", // PipelineJob doesn't have Description
                    CreatedAt = job?.CreatedAt ?? DateTime.UtcNow,
                    SubmittedAt = submittedAt,
                    Variants = g.Select(lj => {
                        var output = lj.Outputs.FirstOrDefault(o => o.IsActive);
                        return new ReviewVariant
                        {
                            LanguageJobId = lj.Id,
                            Language = lj.Language.ToString(),
                            Title = output?.Title ?? "",
                            Description = output?.Description ?? "",
                            VideoUrl = output?.VideoUrl,
                            AudioUrl = output?.VoiceUrl,
                            ThumbnailUrl = output?.ThumbnailUrl,
                            ReviewStatus = lj.ReviewStatus.ToString(),
                            IsApproved = lj.IsApprovedForUpload,
                            Duration = output?.VideoDurationSeconds != null 
                                ? TimeSpan.FromSeconds(output.VideoDurationSeconds.Value).ToString(@"mm\:ss") 
                                : "--:--",
                            FileSize = output?.VideoFileSizeBytes != null 
                                ? FormatFileSize(output.VideoFileSizeBytes.Value) 
                                : "—",
                            Status = lj.VideoStatus == StageStatus.Completed ? "ready" : "processing"
                        };
                    }).ToList()
                };
            })
            .ToList();

        return Ok(ApiResponse<List<ReviewJob>>.Ok(reviewJobs));
    }
}

/// <summary>
/// Request to submit a review decision.
/// </summary>
public class SubmitReviewRequest
{
    /// <summary>
    /// The decision: 'approve', 'reject', or 'request-changes'
    /// </summary>
    public string? Decision { get; set; }
    
    /// <summary>
    /// Optional note for rejection or change request.
    /// </summary>
    public string? Note { get; set; }
}

/// <summary>
/// Job pending review with all language variants.
/// </summary>
public class ReviewJob
{
    public Guid JobId { get; set; }
    public string Topic { get; set; } = string.Empty;
    public string Niche { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime SubmittedAt { get; set; }
    public List<ReviewVariant> Variants { get; set; } = new();
}

/// <summary>
/// A single language variant pending review.
/// </summary>
public class ReviewVariant
{
    public Guid LanguageJobId { get; set; }
    public string Language { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string? VideoUrl { get; set; }
    public string? AudioUrl { get; set; }
    public string? ThumbnailUrl { get; set; }
    public string ReviewStatus { get; set; } = string.Empty;
    public bool IsApproved { get; set; }
    public string? Duration { get; set; }
    public string? FileSize { get; set; }
    public string Status { get; set; } = "ready";
}
