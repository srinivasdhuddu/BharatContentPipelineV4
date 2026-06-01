using SharedLibrary.Enums;

namespace SharedLibrary.Events;

/// <summary>
/// Event raised when video rendering is complete for all language variants.
/// Contains video file paths and URLs for each language.
/// </summary>
public record VideosRenderedEvent
{
    /// <summary>Pipeline job ID this event belongs to.</summary>
    public Guid JobId { get; init; }
    
    /// <summary>Video render results for each language variant.</summary>
    public required List<VideoRenderResult> RenderResults { get; init; }
    
    /// <summary>Image variant number used for rendering (1 or 2).</summary>
    public int SelectedVariant { get; init; }
    
    /// <summary>Total number of videos rendered.</summary>
    public int VideoCount => RenderResults.Count;
    
    /// <summary>Timestamp when video rendering was completed.</summary>
    public DateTime RenderedAt { get; init; } = DateTime.UtcNow;
}

/// <summary>
/// Result of video rendering for a specific language variant.
/// </summary>
public record VideoRenderResult
{
    /// <summary>Language variant ID this video belongs to.</summary>
    public Guid LanguageVariantId { get; init; }
    
    /// <summary>Language of this video.</summary>
    public Language Language { get; init; }
    
    /// <summary>Local file path where the video is stored.</summary>
    public string VideoFilePath { get; init; } = string.Empty;
    
    /// <summary>Public URL of the rendered video.</summary>
    public string? VideoUrl { get; init; }
    
    /// <summary>Local file path where the thumbnail is stored.</summary>
    public string? ThumbnailPath { get; init; }
    
    /// <summary>Duration of the video in seconds.</summary>
    public double DurationSeconds { get; init; }
    
    /// <summary>Video resolution (e.g., "1920x1080").</summary>
    public string? Resolution { get; init; }
    
    /// <summary>File size in bytes.</summary>
    public long FileSizeBytes { get; init; }
}
