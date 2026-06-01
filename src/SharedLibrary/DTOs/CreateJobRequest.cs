using System.ComponentModel.DataAnnotations;
using SharedLibrary.Enums;

namespace SharedLibrary.DTOs;

/// <summary>
/// Request to create a new pipeline job.
/// </summary>
public class CreateJobRequest
{
    [Required, MinLength(3), MaxLength(300)]
    public string Topic     { get; set; } = string.Empty;

    [Required]
    public Niche  Niche     { get; set; }

    public string ToneStyle { get; set; } = "Educational, engaging, respectful, inspiring";

    [Range(5, 30, ErrorMessage = "Duration must be between 5 and 30 minutes.")]
    public int DurationMinutes { get; set; } = 6;
    
    /// <summary>Languages to generate (defaults to all 11).</summary>
    public List<Language>? Languages { get; set; }

    /// <summary>
    /// Primary language the script itself should be written in (source of truth).
    /// Translation service later fans this out to the other <see cref="Languages"/>.
    /// </summary>
    public Language PrimaryLanguage { get; set; } = Language.English;
    
    /// <summary>Whether to auto-upload when approved.</summary>
    public bool AutoUpload { get; set; } = true;

    /// <summary>
    /// V3.1 — Render modes to produce. Flags; default is Slideshow for back-compat.
    /// WorldSim / CharacterAnimated implicitly enable Parallax2_5D (see <see cref="RenderModeExtensions.Normalize"/>).
    /// </summary>
    public RenderMode RenderModes { get; set; } = RenderMode.Slideshow;
}
