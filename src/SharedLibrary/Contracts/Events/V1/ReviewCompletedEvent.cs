using SharedLibrary.Enums;

namespace SharedLibrary.Events;

/// <summary>
/// Event raised when the review process is completed for the pipeline job.
/// Contains approval/rejection status and reviewer feedback.
/// </summary>
public record ReviewCompletedEvent
{
    /// <summary>Pipeline job ID this event belongs to.</summary>
    public Guid JobId { get; init; }
    
    /// <summary>Whether the content was approved.</summary>
    public bool IsApproved { get; init; }
    
    /// <summary>Review results for each language variant.</summary>
    public required List<LanguageReviewResult> ReviewResults { get; init; }
    
    /// <summary>Identifier of the reviewer (user ID or email).</summary>
    public string? ReviewerId { get; init; }
    
    /// <summary>Overall feedback or comments from the reviewer.</summary>
    public string? OverallFeedback { get; init; }
    
    /// <summary>Timestamp when the review was completed.</summary>
    public DateTime ReviewedAt { get; init; } = DateTime.UtcNow;
}

/// <summary>
/// Review result for a specific language variant.
/// </summary>
public record LanguageReviewResult
{
    /// <summary>Language variant ID that was reviewed.</summary>
    public Guid LanguageVariantId { get; init; }
    
    /// <summary>Language that was reviewed.</summary>
    public Language Language { get; init; }
    
    /// <summary>Whether this language variant was approved.</summary>
    public bool IsApproved { get; init; }
    
    /// <summary>Specific feedback for this language variant.</summary>
    public string? Feedback { get; init; }
    
    /// <summary>Specific issues identified during review.</summary>
    public List<string> Issues { get; init; } = [];
}
