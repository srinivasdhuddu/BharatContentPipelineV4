// Moved to SharedLibrary.Models. This file is now obsolete.

/// <summary>
/// Represents a scene with translated narration segment.
/// Visual properties (VisualDescription, Mood, BGMVolumeLevel) remain unchanged
/// as they are universal across languages.
/// </summary>
public class TranslatedScene
{
    /// <summary>
    /// Translated narration segment for this scene.
    /// Character names stay in original language (Sanskrit names are universal).
    /// </summary>
    public string NarrationSegment { get; set; } = string.Empty;

    /// <summary>
    /// Visual description — unchanged across translations.
    /// </summary>
    public string VisualDescription { get; set; } = string.Empty;

    /// <summary>
    /// Scene mood — unchanged across translations.
    /// </summary>
    public string Mood { get; set; } = string.Empty;

    /// <summary>
    /// Background music volume level — unchanged across translations.
    /// </summary>
    public string BGMVolumeLevel { get; set; } = string.Empty;
}
