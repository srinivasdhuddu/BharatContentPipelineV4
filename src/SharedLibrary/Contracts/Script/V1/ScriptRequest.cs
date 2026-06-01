namespace SharedLibrary.Models;

/// <summary>
/// Input contract for requesting a new piece of content from the pipeline.
/// Drives script generation, translation, voice synthesis, and video assembly.
/// </summary>
public class ScriptRequest
{
    public string Topic { get; set; } = string.Empty;
    public ContentNiche Niche { get; set; }
    public string PrimaryLanguage { get; set; } = "en";
    public string ToneStyle { get; set; } = string.Empty;
    public int TargetDurationMinutes { get; set; } = 10;
    public bool IncludeBackgroundMusic { get; set; } = true;
    public bool GenerateChannelVariants { get; set; } = true;
}
