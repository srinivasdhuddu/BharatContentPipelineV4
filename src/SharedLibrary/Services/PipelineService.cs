using System.Collections.Concurrent;
using SharedLibrary.DTOs;
using SharedLibrary.Enums;
using SharedLibrary.Models;

namespace SharedLibrary.Services;

/// <summary>
/// In-memory state machine for pipeline jobs using ConcurrentDictionary.
/// Manages job lifecycle from creation through review to publishing.
/// </summary>
public class PipelineService : IPipelineService
{
    private readonly ConcurrentDictionary<Guid, PipelineJob> _jobs = new();

    /// <summary>
    /// Creates a new pipeline job from a request.
    /// </summary>
    public Task<PipelineJob> StartJobAsync(CreateJobRequest request)
    {
        var job = new PipelineJob
        {
            Id = Guid.NewGuid(),
            Topic = request.Topic,
            Niche = request.Niche,
            ToneStyle = request.ToneStyle,
            Status = JobStatus.Pending,
            ContentStatus = ContentStatus.Draft,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        _jobs.TryAdd(job.Id, job);

        return Task.FromResult(job);
    }

    /// <summary>
    /// Updates the status of an existing job.
    /// </summary>
    public Task<PipelineJob?> UpdateStatusAsync(Guid jobId, ContentStatus newStatus, string? errorMessage = null)
    {
        if (!_jobs.TryGetValue(jobId, out var job))
        {
            return Task.FromResult<PipelineJob?>(null);
        }

        job.ContentStatus = newStatus;
        job.UpdatedAt = DateTime.UtcNow;

        // Update JobStatus based on ContentStatus
        // Note: Some ContentStatus values map to earlier JobStatus values because
        // JobStatus has fewer granular states. The ContentStatus provides detailed tracking
        // while JobStatus provides high-level workflow state.
        job.Status = newStatus switch
        {
            ContentStatus.Draft => JobStatus.Pending,
            ContentStatus.ScriptGenerated => JobStatus.ScriptReady,
            ContentStatus.CharacterRefsGenerated => JobStatus.ScriptReady,
            ContentStatus.ImagesGenerated => JobStatus.ScriptReady,
            ContentStatus.TranslationComplete => JobStatus.TranslationReady,
            ContentStatus.NarrationGenerated => JobStatus.VoiceReady,
            ContentStatus.BGMSelected => JobStatus.VoiceReady,
            ContentStatus.AudioMixed => JobStatus.VoiceReady,
            ContentStatus.VideosRendered => JobStatus.VideoReady,
            ContentStatus.ThumbnailsReady => JobStatus.VideoReady,
            ContentStatus.InReview => JobStatus.AwaitingApproval,
            ContentStatus.Approved => JobStatus.Approved,
            ContentStatus.Rejected => JobStatus.Rejected,
            ContentStatus.NeedsEdit => JobStatus.AwaitingApproval,
            ContentStatus.Publishing => JobStatus.Uploading,
            ContentStatus.Published => JobStatus.Completed,
            ContentStatus.Failed => JobStatus.Failed,
            _ => job.Status
        };

        if (!string.IsNullOrEmpty(errorMessage))
        {
            job.ErrorMessage = errorMessage;
        }

        return Task.FromResult<PipelineJob?>(job);
    }

    /// <summary>
    /// Retrieves a job by ID.
    /// </summary>
    public Task<PipelineJob?> GetJobAsync(Guid jobId)
    {
        _jobs.TryGetValue(jobId, out var job);
        return Task.FromResult(job);
    }

    /// <summary>
    /// Retrieves all jobs, optionally filtered by status.
    /// </summary>
    public Task<IReadOnlyList<PipelineJob>> GetAllJobsAsync(ContentStatus? statusFilter = null, Niche? nicheFilter = null)
    {
        IEnumerable<PipelineJob> query = _jobs.Values;

        if (statusFilter.HasValue)
        {
            query = query.Where(j => j.ContentStatus == statusFilter.Value);
        }

        if (nicheFilter.HasValue)
        {
            query = query.Where(j => j.Niche == nicheFilter.Value);
        }

        var result = query.OrderByDescending(j => j.CreatedAt).ToList();
        return Task.FromResult<IReadOnlyList<PipelineJob>>(result);
    }

    /// <summary>
    /// Submits a review decision for a job.
    /// Handles Approved, Rejected, and NeedsEdit outcomes with optional field edits.
    /// </summary>
    public Task<PipelineJob?> SubmitReviewAsync(Guid jobId, ReviewDecision decision)
    {
        if (!_jobs.TryGetValue(jobId, out var job))
        {
            return Task.FromResult<PipelineJob?>(null);
        }

        job.UpdatedAt = DateTime.UtcNow;

        switch (decision.Outcome)
        {
            case ReviewOutcome.Approved:
                job.ContentStatus = ContentStatus.Approved;
                job.Status = JobStatus.Approved;
                break;

            case ReviewOutcome.Rejected:
                job.ContentStatus = ContentStatus.Rejected;
                job.Status = JobStatus.Rejected;
                job.ErrorMessage = decision.RejectionNote;
                break;

            case ReviewOutcome.NeedsEdit:
                job.ContentStatus = ContentStatus.NeedsEdit;
                job.Status = JobStatus.AwaitingApproval;
                job.ErrorMessage = decision.EditNotes;

                // Apply field edits if provided
                if (decision.FieldEdits != null)
                {
                    ApplyFieldEdits(job, decision.FieldEdits);
                }
                break;
        }

        return Task.FromResult<PipelineJob?>(job);
    }

    /// <summary>
    /// Swaps background music for a job. Stores the new BGM info and marks for re-mixing.
    /// </summary>
    public Task<PipelineJob?> SwapBGMAsync(Guid jobId, BGMSwapRequest bgmRequest)
    {
        if (!_jobs.TryGetValue(jobId, out var job))
        {
            return Task.FromResult<PipelineJob?>(null);
        }

        job.UpdatedAt = DateTime.UtcNow;
        job.CurrentBGMTrackId = bgmRequest.NewBgmTrackId;
        job.CurrentBGMUrl = bgmRequest.NewBgmUrl;
        
        // Mark that audio needs to be re-mixed after BGM change
        if (job.ContentStatus >= ContentStatus.AudioMixed)
        {
            job.ContentStatus = ContentStatus.BGMSelected;
        }

        return Task.FromResult<PipelineJob?>(job);
    }

    /// <summary>
    /// Regenerates a character reference image if the reviewer doesn't like the design.
    /// Returns a result indicating success, job not found, or character not found.
    /// </summary>
    public Task<CharacterRegenerationResult> RegenerateCharacterAsync(Guid jobId, CharacterRegenerationRequest request)
    {
        if (!_jobs.TryGetValue(jobId, out var job))
        {
            return Task.FromResult(new CharacterRegenerationResult 
            { 
                Success = false, 
                ErrorCode = CharacterRegenerationError.JobNotFound 
            });
        }

        var character = job.CharacterReferences.FirstOrDefault(c => c.CharacterId == request.CharacterId);
        if (character == null)
        {
            return Task.FromResult(new CharacterRegenerationResult 
            { 
                Success = false, 
                ErrorCode = CharacterRegenerationError.CharacterNotFound 
            });
        }

        // Mark character for regeneration
        character.RegenerationRequested = true;
        character.RegenerationPromptHints = request.NewPromptHints;

        job.UpdatedAt = DateTime.UtcNow;

        // If images were already generated, we need to regenerate them after character update
        if (job.ContentStatus >= ContentStatus.ImagesGenerated)
        {
            job.ContentStatus = ContentStatus.CharacterRefsGenerated;
        }

        return Task.FromResult(new CharacterRegenerationResult 
        { 
            Success = true, 
            Job = job 
        });
    }

    /// <summary>
    /// Applies field edits from review feedback to the job.
    /// </summary>
    private static void ApplyFieldEdits(PipelineJob job, ReviewFieldEdits edits)
    {
        if (!string.IsNullOrEmpty(edits.Title) && job.Script != null)
        {
            job.Script.Title = edits.Title;
        }

        if (!string.IsNullOrEmpty(edits.Description) && job.Script != null)
        {
            job.Script.Description = edits.Description;
        }

        if (edits.Tags != null && edits.Tags.Count > 0 && job.Script != null)
        {
            job.Script.Tags = edits.Tags;
        }

        if (!string.IsNullOrEmpty(edits.ThumbnailText) && job.Script != null)
        {
            job.Script.ThumbnailText = edits.ThumbnailText;
        }
    }
}

/// <summary>
/// Interface for pipeline service operations.
/// </summary>
public interface IPipelineService
{
    Task<PipelineJob> StartJobAsync(CreateJobRequest request);
    Task<PipelineJob?> UpdateStatusAsync(Guid jobId, ContentStatus newStatus, string? errorMessage = null);
    Task<PipelineJob?> GetJobAsync(Guid jobId);
    Task<IReadOnlyList<PipelineJob>> GetAllJobsAsync(ContentStatus? statusFilter = null, Niche? nicheFilter = null);
    Task<PipelineJob?> SubmitReviewAsync(Guid jobId, ReviewDecision decision);
    Task<PipelineJob?> SwapBGMAsync(Guid jobId, BGMSwapRequest bgmRequest);
    Task<CharacterRegenerationResult> RegenerateCharacterAsync(Guid jobId, CharacterRegenerationRequest request);
}

/// <summary>
/// Review decision submitted by a reviewer.
/// </summary>
public class ReviewDecision
{
    /// <summary>The review outcome: Approved, Rejected, or NeedsEdit.</summary>
    public ReviewOutcome Outcome { get; set; }

    /// <summary>Note explaining rejection reason (when Outcome is Rejected).</summary>
    public string? RejectionNote { get; set; }

    /// <summary>Notes describing required edits (when Outcome is NeedsEdit).</summary>
    public string? EditNotes { get; set; }

    /// <summary>Specific field edits to apply (when Outcome is NeedsEdit).</summary>
    public ReviewFieldEdits? FieldEdits { get; set; }
}

/// <summary>
/// Possible outcomes of a content review.
/// </summary>
public enum ReviewOutcome
{
    /// <summary>Content is approved for publishing.</summary>
    Approved,

    /// <summary>Content is rejected and will not be published.</summary>
    Rejected,

    /// <summary>Content needs edits before it can be approved.</summary>
    NeedsEdit
}

/// <summary>
/// Specific field edits from review feedback.
/// </summary>
public class ReviewFieldEdits
{
    /// <summary>Updated title (if any).</summary>
    public string? Title { get; set; }

    /// <summary>Updated description (if any).</summary>
    public string? Description { get; set; }

    /// <summary>Updated tags (if any).</summary>
    public List<string>? Tags { get; set; }

    /// <summary>Updated thumbnail text (if any).</summary>
    public string? ThumbnailText { get; set; }
}

/// <summary>
/// Request to swap background music for a job.
/// </summary>
public class BGMSwapRequest
{
    /// <summary>ID of the new BGM track to use.</summary>
    public string NewBgmTrackId { get; set; } = string.Empty;

    /// <summary>URL of the new BGM track.</summary>
    public string NewBgmUrl { get; set; } = string.Empty;
}

/// <summary>
/// Request to regenerate a character reference image.
/// </summary>
public class CharacterRegenerationRequest
{
    /// <summary>ID of the character to regenerate.</summary>
    public string CharacterId { get; set; } = string.Empty;

    /// <summary>Optional hints to guide the regeneration prompt.</summary>
    public string? NewPromptHints { get; set; }
}

/// <summary>
/// Result of a character regeneration request.
/// </summary>
public class CharacterRegenerationResult
{
    /// <summary>Whether the regeneration request was successful.</summary>
    public bool Success { get; set; }

    /// <summary>Error code if the request failed.</summary>
    public CharacterRegenerationError? ErrorCode { get; set; }

    /// <summary>The updated job (if successful).</summary>
    public PipelineJob? Job { get; set; }
}

/// <summary>
/// Error codes for character regeneration failures.
/// </summary>
public enum CharacterRegenerationError
{
    /// <summary>The specified job was not found.</summary>
    JobNotFound,

    /// <summary>The specified character was not found in the job.</summary>
    CharacterNotFound
}
