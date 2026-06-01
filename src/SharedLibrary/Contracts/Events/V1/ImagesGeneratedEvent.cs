using SharedLibrary.Models;

namespace SharedLibrary.Events;

/// <summary>
/// Event raised when scene images have been generated for all variants.
/// Contains variant information for A/B testing different visual styles.
/// </summary>
public record ImagesGeneratedEvent
{
    /// <summary>Pipeline job ID this event belongs to.</summary>
    public Guid JobId { get; init; }
    
    /// <summary>
    /// Scene images organized by variant number.
    /// Key: Variant number (1 or 2), Value: List of scene images for that variant.
    /// </summary>
    public required Dictionary<int, List<SceneImageResult>> SceneImagesByVariant { get; init; }
    
    /// <summary>Total number of variants generated.</summary>
    public int VariantCount => SceneImagesByVariant.Count;
    
    /// <summary>Total number of scenes per variant.</summary>
    public int SceneCount => SceneImagesByVariant.Values.FirstOrDefault()?.Count ?? 0;
    
    /// <summary>Total number of images generated across all variants.</summary>
    public int TotalImageCount => SceneImagesByVariant.Values.Sum(v => v.Count);
    
    /// <summary>Timestamp when the images were generated.</summary>
    public DateTime GeneratedAt { get; init; } = DateTime.UtcNow;
}
