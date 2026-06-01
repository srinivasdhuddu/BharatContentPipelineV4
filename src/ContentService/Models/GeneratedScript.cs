namespace ContentService.Models;

/// <summary>
/// The complete, pipeline-ready output of a single content generation run.
/// Acts as the master document passed between all downstream services —
/// translation, voice synthesis, image generation, and video assembly
/// all read from this record rather than re-querying Claude.
/// </summary>
public class GeneratedScript
{
    public Guid ScriptId { get; set; } = Guid.NewGuid();

    // ── YouTube Metadata ─────────────────────────────────────────────────────

    /// <summary>Video title optimised for the target language and niche.</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>YouTube description (supports hashtags and timestamps).</summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>YouTube tags list (max 500 chars combined when joined).</summary>
    public List<string> Tags { get; set; } = [];

    /// <summary>Text overlay copy for the thumbnail image generator.</summary>
    public string ThumbnailText { get; set; } = string.Empty;

    /// <summary>Search-optimised keywords injected into description and closed captions.</summary>
    public List<string> SEOKeywords { get; set; } = [];

    /// <summary>Human-readable runtime estimate (e.g. "9 min 45 sec").</summary>
    public string DurationEstimate { get; set; } = string.Empty;

    // ── Narration ────────────────────────────────────────────────────────────

    /// <summary>
    /// Full narration text in <see cref="Language"/>.
    /// Kept as a flat string alongside <see cref="Scenes"/> so the voice service
    /// can synthesise a single continuous take if preferred over scene-by-scene.
    /// </summary>
    public string NarrationText { get; set; } = string.Empty;

    // ── Visual Bible ─────────────────────────────────────────────────────────

    /// <summary>
    /// The Character Bible for this script. Every character that appears in any
    /// scene must have an entry here. Image generation services resolve
    /// <see cref="SceneDescription.CharactersInScene"/> IDs against this list
    /// to apply reference-image conditioning for visual consistency.
    /// </summary>
    public List<Character> Characters { get; set; } = [];

    /// <summary>
    /// Ordered scene breakdown. The video assembler stitches images and narration
    /// segments in <see cref="SceneDescription.SceneNumber"/> order.
    /// </summary>
    public List<SceneDescription> Scenes { get; set; } = [];

    /// <summary>
    /// Locked art style applied to every scene image prompt.
    /// Stored here so a single change propagates to all scenes at render time
    /// rather than being duplicated inside each <see cref="SceneDescription"/>.
    /// Example: "Raja Ravi Varma oil-painting style, rich jewel-tone palette,
    /// warm golden-hour lighting, ornate temple and forest backgrounds."
    /// </summary>
    public string VisualArtStyle { get; set; } = string.Empty;

    // ── Classification ───────────────────────────────────────────────────────

    /// <summary>Content category string (mirrors <see cref="ContentNiche"/> enum name).</summary>
    public string Niche { get; set; } = string.Empty;

    /// <summary>BCP-47 language code of the rendered script (e.g. "hi", "te", "ta").</summary>
    public string Language { get; set; } = string.Empty;

    /// <summary>Dominant emotional tone used for BGM selection and colour-grade preset.</summary>
    public MoodKeyword OverallMood { get; set; }

    // ── Audit ────────────────────────────────────────────────────────────────

    public DateTime GeneratedAt { get; set; } = DateTime.UtcNow;
}
