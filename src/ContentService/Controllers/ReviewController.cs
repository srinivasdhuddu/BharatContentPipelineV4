using Microsoft.AspNetCore.Authorization;
using SharedLibrary.Security;
using Microsoft.AspNetCore.Mvc;
using SharedLibrary.Enums;
using SharedLibrary.Models;
using SharedLibrary.Services;

namespace ContentService.Controllers;

/// <summary>
/// Controller for review workflow - allows reviewers to preview, approve, reject,
/// or request edits on pipeline jobs before publishing.
/// </summary>
[Authorize(Roles = BharatRoles.ReviewerOrAbove)]
[ApiController]
[Route("api/[controller]")]
public class ReviewController : ControllerBase
{
    private readonly IPipelineService _pipelineService;
    private readonly ILogger<ReviewController> _logger;

    public ReviewController(IPipelineService pipelineService, ILogger<ReviewController> logger)
    {
        _pipelineService = pipelineService;
        _logger = logger;
    }

    /// <summary>
    /// Get all jobs pending review.
    /// Returns jobs with ContentStatus = InReview, ThumbnailsReady, or NeedsEdit.
    /// </summary>
    [HttpGet("pending")]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<PipelineJob>>), 200)]
    public async Task<IActionResult> GetPendingJobs([FromQuery] Niche? niche = null)
    {
        try
        {
            // Get jobs that are ready for review (InReview) or need attention (NeedsEdit)
            var allJobs = await _pipelineService.GetAllJobsAsync(nicheFilter: niche);
            
            var pendingJobs = allJobs.Where(j => 
                j.ContentStatus == ContentStatus.InReview ||
                j.ContentStatus == ContentStatus.ThumbnailsReady ||
                j.ContentStatus == ContentStatus.NeedsEdit)
                .ToList();

            return Ok(ApiResponse<IReadOnlyList<PipelineJob>>.Ok(pendingJobs));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to get pending review jobs");
            return StatusCode(500, ApiResponse<IReadOnlyList<PipelineJob>>.Fail(ex.Message));
        }
    }

    /// <summary>
    /// Get a summary of the review queue for dashboard display.
    /// </summary>
    [HttpGet("summary")]
    [ProducesResponseType(typeof(ApiResponse<ReviewSummary>), 200)]
    public async Task<IActionResult> GetReviewSummary()
    {
        try
        {
            var allJobs = await _pipelineService.GetAllJobsAsync();

            var summary = new ReviewSummary
            {
                TotalPendingReview = allJobs.Count(j => j.ContentStatus == ContentStatus.InReview),
                TotalNeedsEdit = allJobs.Count(j => j.ContentStatus == ContentStatus.NeedsEdit),
                TotalReadyForReview = allJobs.Count(j => j.ContentStatus == ContentStatus.ThumbnailsReady),
                TotalApproved = allJobs.Count(j => j.ContentStatus == ContentStatus.Approved),
                TotalRejected = allJobs.Count(j => j.ContentStatus == ContentStatus.Rejected),
                TotalPublished = allJobs.Count(j => j.ContentStatus == ContentStatus.Published),
                ByNiche = allJobs
                    .Where(j => j.ContentStatus == ContentStatus.InReview || 
                                j.ContentStatus == ContentStatus.ThumbnailsReady ||
                                j.ContentStatus == ContentStatus.NeedsEdit)
                    .GroupBy(j => j.Niche)
                    .ToDictionary(g => g.Key.ToString(), g => g.Count()),
                OldestPendingDate = allJobs
                    .Where(j => j.ContentStatus == ContentStatus.InReview ||
                                j.ContentStatus == ContentStatus.ThumbnailsReady)
                    .OrderBy(j => j.CreatedAt)
                    .FirstOrDefault()?.CreatedAt
            };

            return Ok(ApiResponse<ReviewSummary>.Ok(summary));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to get review summary");
            return StatusCode(500, ApiResponse<ReviewSummary>.Fail(ex.Message));
        }
    }

    /// <summary>
    /// Get a specific job with all variants previewable.
    /// Includes script, character references, scene images, and language variants.
    /// </summary>
    [HttpGet("jobs/{id:guid}")]
    [ProducesResponseType(typeof(ApiResponse<JobPreviewResponse>), 200)]
    [ProducesResponseType(typeof(ApiResponse<JobPreviewResponse>), 404)]
    public async Task<IActionResult> GetJobForReview(Guid id)
    {
        try
        {
            var job = await _pipelineService.GetJobAsync(id);
            if (job == null)
            {
                return NotFound(ApiResponse<JobPreviewResponse>.Fail($"Job {id} not found"));
            }

            var preview = new JobPreviewResponse
            {
                Job = job,
                PreviewUrls = BuildPreviewUrls(job)
            };

            return Ok(ApiResponse<JobPreviewResponse>.Ok(preview));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to get job {JobId} for review", id);
            return StatusCode(500, ApiResponse<JobPreviewResponse>.Fail(ex.Message));
        }
    }

    /// <summary>
    /// Submit a review decision for a job.
    /// Supports Approved, Rejected, or NeedsEdit outcomes.
    /// </summary>
    [HttpPost("jobs/{id:guid}/review")]
    [ProducesResponseType(typeof(ApiResponse<PipelineJob>), 200)]
    [ProducesResponseType(typeof(ApiResponse<PipelineJob>), 400)]
    [ProducesResponseType(typeof(ApiResponse<PipelineJob>), 404)]
    public async Task<IActionResult> SubmitReview(Guid id, [FromBody] ReviewDecision decision)
    {
        try
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ApiResponse<PipelineJob>.Fail("Invalid review decision"));
            }

            // Validate rejection must have a note
            if (decision.Outcome == ReviewOutcome.Rejected && string.IsNullOrWhiteSpace(decision.RejectionNote))
            {
                return BadRequest(ApiResponse<PipelineJob>.Fail("Rejection requires a note explaining the reason"));
            }

            var job = await _pipelineService.SubmitReviewAsync(id, decision);
            if (job == null)
            {
                return NotFound(ApiResponse<PipelineJob>.Fail($"Job {id} not found"));
            }

            _logger.LogInformation("Review submitted for job {JobId}: {Outcome}", id, decision.Outcome);
            return Ok(ApiResponse<PipelineJob>.Ok(job));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to submit review for job {JobId}", id);
            return StatusCode(500, ApiResponse<PipelineJob>.Fail(ex.Message));
        }
    }

    /// <summary>
    /// Edit job fields (title, description, tags, thumbnail text).
    /// Used when reviewer wants to make corrections without full rejection.
    /// </summary>
    [HttpPost("jobs/{id:guid}/edit")]
    [ProducesResponseType(typeof(ApiResponse<PipelineJob>), 200)]
    [ProducesResponseType(typeof(ApiResponse<PipelineJob>), 400)]
    [ProducesResponseType(typeof(ApiResponse<PipelineJob>), 404)]
    public async Task<IActionResult> EditJob(Guid id, [FromBody] ReviewFieldEdits edits)
    {
        try
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ApiResponse<PipelineJob>.Fail("Invalid edit request"));
            }

            // Apply edits via NeedsEdit review decision with field edits
            var editedFields = new List<string>();
            if (!string.IsNullOrEmpty(edits.Title)) editedFields.Add("title");
            if (!string.IsNullOrEmpty(edits.Description)) editedFields.Add("description");
            if (edits.Tags != null && edits.Tags.Count > 0) editedFields.Add("tags");
            if (!string.IsNullOrEmpty(edits.ThumbnailText)) editedFields.Add("thumbnailText");
            
            var decision = new ReviewDecision
            {
                Outcome = ReviewOutcome.NeedsEdit,
                EditNotes = editedFields.Count > 0 
                    ? $"Field edits applied: {string.Join(", ", editedFields)}" 
                    : "Field edits applied by reviewer",
                FieldEdits = edits
            };

            var job = await _pipelineService.SubmitReviewAsync(id, decision);
            if (job == null)
            {
                return NotFound(ApiResponse<PipelineJob>.Fail($"Job {id} not found"));
            }

            _logger.LogInformation("Job {JobId} edited by reviewer", id);
            return Ok(ApiResponse<PipelineJob>.Ok(job));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to edit job {JobId}", id);
            return StatusCode(500, ApiResponse<PipelineJob>.Fail(ex.Message));
        }
    }

    /// <summary>
    /// Swap background music for a job.
    /// Triggers re-mixing if audio was already mixed.
    /// </summary>
    [HttpPost("jobs/{id:guid}/swap-bgm")]
    [ProducesResponseType(typeof(ApiResponse<PipelineJob>), 200)]
    [ProducesResponseType(typeof(ApiResponse<PipelineJob>), 400)]
    [ProducesResponseType(typeof(ApiResponse<PipelineJob>), 404)]
    public async Task<IActionResult> SwapBGM(Guid id, [FromBody] BGMSwapRequest request)
    {
        try
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ApiResponse<PipelineJob>.Fail("Invalid BGM swap request"));
            }

            if (string.IsNullOrWhiteSpace(request.NewBgmTrackId))
            {
                return BadRequest(ApiResponse<PipelineJob>.Fail("NewBgmTrackId is required"));
            }

            var job = await _pipelineService.SwapBGMAsync(id, request);
            if (job == null)
            {
                return NotFound(ApiResponse<PipelineJob>.Fail($"Job {id} not found"));
            }

            // Sanitize user input for logging to prevent log forging
            var sanitizedTrackId = SanitizeForLogging(request.NewBgmTrackId);
            _logger.LogInformation("BGM swapped for job {JobId} to track {TrackId}", id, sanitizedTrackId);
            return Ok(ApiResponse<PipelineJob>.Ok(job));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to swap BGM for job {JobId}", id);
            return StatusCode(500, ApiResponse<PipelineJob>.Fail(ex.Message));
        }
    }

    /// <summary>
    /// Request regeneration of a character reference image.
    /// Used when reviewer doesn't like the character design.
    /// </summary>
    [HttpPost("jobs/{id:guid}/regenerate-character/{charId}")]
    [ProducesResponseType(typeof(ApiResponse<PipelineJob>), 200)]
    [ProducesResponseType(typeof(ApiResponse<PipelineJob>), 400)]
    [ProducesResponseType(typeof(ApiResponse<PipelineJob>), 404)]
    public async Task<IActionResult> RegenerateCharacter(
        Guid id, 
        string charId, 
        [FromBody] CharacterRegenerationHints? hints = null)
    {
        try
        {
            var request = new CharacterRegenerationRequest
            {
                CharacterId = charId,
                NewPromptHints = hints?.PromptHints
            };

            var result = await _pipelineService.RegenerateCharacterAsync(id, request);
            
            if (!result.Success)
            {
                return result.ErrorCode switch
                {
                    CharacterRegenerationError.JobNotFound => 
                        NotFound(ApiResponse<PipelineJob>.Fail($"Job {id} not found")),
                    CharacterRegenerationError.CharacterNotFound => 
                        NotFound(ApiResponse<PipelineJob>.Fail($"Character not found in job {id}")),
                    _ => BadRequest(ApiResponse<PipelineJob>.Fail("Character regeneration failed"))
                };
            }

            // Sanitize user input for logging to prevent log forging
            var sanitizedCharId = SanitizeForLogging(charId);
            _logger.LogInformation("Character {CharId} regeneration requested for job {JobId}", sanitizedCharId, id);
            return Ok(ApiResponse<PipelineJob>.Ok(result.Job!));
        }
        catch (Exception ex)
        {
            // Sanitize user input for logging to prevent log forging
            var sanitizedCharId = SanitizeForLogging(charId);
            _logger.LogError(ex, "Failed to regenerate character {CharId} for job {JobId}", sanitizedCharId, id);
            return StatusCode(500, ApiResponse<PipelineJob>.Fail(ex.Message));
        }
    }

    /// <summary>
    /// Build preview URLs for all variants of a job.
    /// </summary>
    private static JobPreviewUrls BuildPreviewUrls(PipelineJob job)
    {
        var urls = new JobPreviewUrls
        {
            CharacterReferenceUrls = job.CharacterReferences
                .ToDictionary(c => c.CharacterId, c => c.ReferenceImageUrl),
            
            SceneImageUrls = job.SceneImagesByVariant
                .ToDictionary(
                    kvp => kvp.Key,
                    kvp => kvp.Value.Select(s => new ScenePreview 
                    { 
                        SceneNumber = s.SceneNumber, 
                        ImageUrl = s.ImageUrl 
                    }).ToList()),
            
            LanguageVariantUrls = job.LanguageVariants
                .ToDictionary(
                    lv => lv.Language.ToString(),
                    lv => new LanguageVariantPreview
                    {
                        LanguageCode = lv.Language.ToString(),
                        NarrationUrl = lv.AudioUrl,
                        VideoUrl = lv.VideoUrl ?? job.DubbedVideoUrls.GetValueOrDefault(lv.Language.ToString()),
                        ThumbnailUrl = lv.ThumbnailPath
                    }),
            
            CurrentBGMUrl = job.CurrentBGMUrl
        };

        return urls;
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

/// <summary>
/// Summary of review queue for dashboard.
/// </summary>
public class ReviewSummary
{
    /// <summary>Jobs currently in review.</summary>
    public int TotalPendingReview { get; set; }

    /// <summary>Jobs that need edits after review feedback.</summary>
    public int TotalNeedsEdit { get; set; }

    /// <summary>Jobs ready for review (thumbnails complete).</summary>
    public int TotalReadyForReview { get; set; }

    /// <summary>Jobs approved and ready for publishing.</summary>
    public int TotalApproved { get; set; }

    /// <summary>Jobs rejected.</summary>
    public int TotalRejected { get; set; }

    /// <summary>Jobs already published.</summary>
    public int TotalPublished { get; set; }

    /// <summary>Pending jobs by niche.</summary>
    public Dictionary<string, int> ByNiche { get; set; } = new();

    /// <summary>Oldest pending job date (for queue age tracking).</summary>
    public DateTime? OldestPendingDate { get; set; }
}

/// <summary>
/// Response containing job details and all preview URLs.
/// </summary>
public class JobPreviewResponse
{
    /// <summary>The pipeline job with all data.</summary>
    public PipelineJob Job { get; set; } = null!;

    /// <summary>Preview URLs organized for easy access.</summary>
    public JobPreviewUrls PreviewUrls { get; set; } = null!;
}

/// <summary>
/// Organized preview URLs for a job.
/// </summary>
public class JobPreviewUrls
{
    /// <summary>Character reference image URLs by character ID.</summary>
    public Dictionary<string, string> CharacterReferenceUrls { get; set; } = new();

    /// <summary>Scene image URLs by variant number.</summary>
    public Dictionary<int, List<ScenePreview>> SceneImageUrls { get; set; } = new();

    /// <summary>Language variant preview data by language code.</summary>
    public Dictionary<string, LanguageVariantPreview> LanguageVariantUrls { get; set; } = new();

    /// <summary>Current BGM URL if set.</summary>
    public string? CurrentBGMUrl { get; set; }
}

/// <summary>
/// Scene image preview info.
/// </summary>
public class ScenePreview
{
    public int SceneNumber { get; set; }
    public string ImageUrl { get; set; } = string.Empty;
}

/// <summary>
/// Language variant preview URLs.
/// </summary>
public class LanguageVariantPreview
{
    public string LanguageCode { get; set; } = string.Empty;
    public string? NarrationUrl { get; set; }
    public string? VideoUrl { get; set; }
    public string? ThumbnailUrl { get; set; }
}

/// <summary>
/// Optional hints for character regeneration.
/// </summary>
public class CharacterRegenerationHints
{
    /// <summary>Hints for the image generation prompt (e.g., "younger", "more traditional attire").</summary>
    public string? PromptHints { get; set; }
}
