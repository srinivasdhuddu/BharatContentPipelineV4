using SharedLibrary.Enums;

namespace SharedLibrary.Models;

/// <summary>
/// Top-level record for one content creation job (1 topic → 11 language videos).
/// </summary>
public class PipelineJob
{
    public Guid         Id               { get; set; } = Guid.NewGuid();
    public string       Topic            { get; set; } = string.Empty;
    public Niche        Niche            { get; set; }
    public string       ToneStyle        { get; set; } = "Educational, engaging, respectful";
    public JobStatus    Status           { get; set; } = JobStatus.Pending;
    
    /// <summary>
    /// Detailed content status tracking through all pipeline stages.
    /// </summary>
    public ContentStatus ContentStatus   { get; set; } = ContentStatus.Draft;
    
    public string?      ErrorMessage     { get; set; }
    public DateTime     CreatedAt        { get; set; } = DateTime.UtcNow;
    public DateTime     UpdatedAt        { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// V3.1 — Render modes chosen for this job ([Flags]). Defaults to <see cref="RenderMode.Slideshow"/>
    /// so legacy rows and legacy API callers keep the exact existing Shotstack behavior.
    /// </summary>
    public RenderMode   RenderModes      { get; set; } = RenderMode.Slideshow;

    /// <summary>
    /// Target video duration in minutes as selected by the user on job creation.
    /// Drives script word-count target, Claude max_tokens, scene count, etc.
    /// Default 6 matches historical behavior for jobs created before this column existed.
    /// </summary>
    public int          DurationMinutes  { get; set; } = 6;

    // Navigation — populated as pipeline progresses
    public Script?              Script           { get; set; }
    public List<LanguageVariant> LanguageVariants { get; set; } = [];
    
    // Stage outputs
    
    /// <summary>
    /// Generated character reference images for consistent character appearance across scenes.
    /// Each entry contains the character ID, name, and reference image paths.
    /// </summary>
    public List<CharacterReference> CharacterReferences { get; set; } = [];
    
    /// <summary>
    /// Scene images organized by variant number.
    /// Key: Variant number (1 or 2), Value: List of scene images for that variant.
    /// </summary>
    public Dictionary<int, List<SceneImageResult>> SceneImagesByVariant { get; set; } = new();
    
    /// <summary>
    /// Dubbed video URLs mapped by language code.
    /// Key: ISO language code (e.g., "hi", "ta", "te"), Value: Video URL.
    /// </summary>
    public Dictionary<string, string> DubbedVideoUrls { get; set; } = new();
    
    // BGM tracking
    
    /// <summary>
    /// Current background music track ID.
    /// </summary>
    public string? CurrentBGMTrackId { get; set; }
    
    /// <summary>
    /// Current background music URL.
    /// </summary>
    public string? CurrentBGMUrl { get; set; }
}

/// <summary>
/// Reference image result for a character, used for visual consistency across scenes.
/// </summary>
public class CharacterReference
{
    /// <summary>Character identifier from the script.</summary>
    public string CharacterId { get; set; } = string.Empty;
    
    /// <summary>Character name for reference.</summary>
    public string CharacterName { get; set; } = string.Empty;
    
    /// <summary>Public URL of the generated reference image.</summary>
    public string ReferenceImageUrl { get; set; } = string.Empty;
    
    /// <summary>Local file path where the reference image is stored.</summary>
    public string LocalFilePath { get; set; } = string.Empty;
    
    /// <summary>Whether regeneration has been requested for this character.</summary>
    public bool RegenerationRequested { get; set; }
    
    /// <summary>Optional hints to guide regeneration prompt.</summary>
    public string? RegenerationPromptHints { get; set; }
}

/// <summary>
/// Result of a scene image generation stored in PipelineJob.
/// </summary>
public class SceneImageResult
{
    /// <summary>Scene number this image was generated for.</summary>
    public int SceneNumber { get; set; }
    
    /// <summary>Variant number (1 or 2) of this generated image.</summary>
    public int VariantNumber { get; set; }
    
    /// <summary>Public URL of the generated image.</summary>
    public string ImageUrl { get; set; } = string.Empty;
    
    /// <summary>Local file system path where the image was saved.</summary>
    public string LocalFilePath { get; set; } = string.Empty;
    
    /// <summary>File size in bytes.</summary>
    public long FileSizeBytes { get; set; }
}
