using SharedLibrary.Enums;

namespace SharedLibrary.Events;

/// <summary>
/// Event raised when audio mixing (narration + BGM) is complete for language variants.
/// Contains the mixed audio file paths and URLs.
/// </summary>
public record AudioMixedEvent
{
    /// <summary>Pipeline job ID this event belongs to.</summary>
    public Guid JobId { get; init; }
    
    /// <summary>Audio mix results for each language variant.</summary>
    public required List<AudioMixResult> MixResults { get; init; }
    
    /// <summary>BGM track ID used in the mix.</summary>
    public string? BGMTrackId { get; init; }
    
    /// <summary>Total number of audio mixes completed.</summary>
    public int MixCount => MixResults.Count;
    
    /// <summary>Timestamp when the audio mixing was completed.</summary>
    public DateTime MixedAt { get; init; } = DateTime.UtcNow;
}

/// <summary>
/// Result of audio mixing for a specific language variant.
/// </summary>
public record AudioMixResult
{
    /// <summary>Language variant ID this mix belongs to.</summary>
    public Guid LanguageVariantId { get; init; }
    
    /// <summary>Language of this audio mix.</summary>
    public Language Language { get; init; }
    
    /// <summary>Local file path where the mixed audio is stored.</summary>
    public string MixedAudioFilePath { get; init; } = string.Empty;
    
    /// <summary>Public URL of the mixed audio.</summary>
    public string? MixedAudioUrl { get; init; }
    
    /// <summary>Duration of the mixed audio in seconds.</summary>
    public double DurationSeconds { get; init; }
}
