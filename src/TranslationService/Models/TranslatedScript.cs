// Moved to SharedLibrary.Models. This file is now obsolete.

/// <summary>
/// Represents a fully translated script for a specific language.
/// </summary>
public class TranslatedScript
{
    /// <summary>
    /// Translated title of the content.
    /// </summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>
    /// Translated description/summary.
    /// </summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>
    /// Translated tags for SEO/discovery.
    /// </summary>
    public List<string> Tags { get; set; } = [];

    /// <summary>
    /// Full translated narration text with section markers preserved.
    /// </summary>
    public string NarrationText { get; set; } = string.Empty;

    /// <summary>
    /// Translated thumbnail text overlay.
    /// </summary>
    public string ThumbnailText { get; set; } = string.Empty;

    /// <summary>
    /// Individual translated scenes with visual metadata preserved.
    /// </summary>
    public List<TranslatedScene> Scenes { get; set; } = [];
}
