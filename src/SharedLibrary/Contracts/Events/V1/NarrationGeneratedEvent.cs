using SharedLibrary.Enums;

namespace SharedLibrary.Events;

/// <summary>
/// Event raised when voice narration audio has been generated for language variants.
/// Contains audio file paths and URLs for each language.
/// </summary>
public record NarrationGeneratedEvent
{
    /// <summary>Pipeline job ID this event belongs to.</summary>
    public Guid JobId { get; init; }
    
    /// <summary>Narration results for each language variant.</summary>
    public required List<NarrationResult> NarrationResults { get; init; }
    
    /// <summary>Total number of narrations generated.</summary>
    public int NarrationCount => NarrationResults.Count;
    
    /// <summary>Timestamp when the narrations were generated.</summary>
    public DateTime GeneratedAt { get; init; } = DateTime.UtcNow;
}

/// <summary>
/// Result of narration generation for a specific language.
/// </summary>
public record NarrationResult
{
    /// <summary>Language variant ID this narration belongs to.</summary>
    public Guid LanguageVariantId { get; init; }
    
    /// <summary>Language of this narration.</summary>
    public Language Language { get; init; }
    
    /// <summary>Local file path where the audio is stored.</summary>
    public string AudioFilePath { get; init; } = string.Empty;
    
    /// <summary>Public URL of the generated audio.</summary>
    public string? AudioUrl { get; init; }
    
    /// <summary>Duration of the audio in seconds.</summary>
    public double DurationSeconds { get; init; }
}
