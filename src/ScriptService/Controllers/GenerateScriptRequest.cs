using System.ComponentModel.DataAnnotations;
using SharedLibrary.Enums;

namespace ScriptService.Controllers;

public class GenerateScriptRequest
{
    public Guid   JobId     { get; set; }

    [Required, MinLength(3), MaxLength(300)]
    public string Topic     { get; set; } = string.Empty;

    [Required]
    public Niche  Niche     { get; set; }

    public string ToneStyle { get; set; } = "Educational, engaging, respectful, inspiring";

    [Range(5, 30, ErrorMessage = "Duration must be between 5 and 30 minutes.")]
    public int DurationMinutes { get; set; } = 6;

    /// <summary>Language the script should be written in. Defaults to English.</summary>
    public Language Language { get; set; } = Language.English;
}
