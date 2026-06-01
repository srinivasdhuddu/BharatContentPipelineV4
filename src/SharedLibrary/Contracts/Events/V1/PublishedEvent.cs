using SharedLibrary.Enums;

namespace SharedLibrary.Events;

/// <summary>
/// Event raised when videos have been successfully published to platforms (e.g., YouTube).
/// Contains publication URLs and metadata for each language variant.
/// </summary>
public record PublishedEvent
{
    /// <summary>Pipeline job ID this event belongs to.</summary>
    public Guid JobId { get; init; }
    
    /// <summary>Publication results for each language variant.</summary>
    public required List<PublicationResult> PublicationResults { get; init; }
    
    /// <summary>Total number of videos published.</summary>
    public int PublishedCount => PublicationResults.Count(p => p.IsPublished);
    
    /// <summary>Number of languages that failed to publish.</summary>
    public int FailedCount => PublicationResults.Count(p => !p.IsPublished);
    
    /// <summary>Timestamp when publishing was completed.</summary>
    public DateTime PublishedAt { get; init; } = DateTime.UtcNow;
}

/// <summary>
/// Publication result for a specific language variant.
/// </summary>
public record PublicationResult
{
    /// <summary>Language variant ID that was published.</summary>
    public Guid LanguageVariantId { get; init; }
    
    /// <summary>Language of this publication.</summary>
    public Language Language { get; init; }
    
    /// <summary>Whether the video was successfully published.</summary>
    public bool IsPublished { get; init; }
    
    /// <summary>Platform where the video was published (e.g., "YouTube").</summary>
    public string Platform { get; init; } = "YouTube";
    
    /// <summary>Platform-specific video ID (e.g., YouTube video ID).</summary>
    public string? PlatformVideoId { get; init; }
    
    /// <summary>Full URL to the published video.</summary>
    public string? PublishedUrl { get; init; }
    
    /// <summary>Error message if publication failed.</summary>
    public string? ErrorMessage { get; init; }
    
    /// <summary>Timestamp when this specific video was published.</summary>
    public DateTime? PublishedAt { get; init; }
}
