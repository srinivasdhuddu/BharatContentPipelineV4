namespace SharedLibrary.Models;

/// <summary>
/// The complete, pipeline-ready output of a single content generation run.
/// Acts as the master document passed between all downstream services.
/// </summary>
public class GeneratedScript
{
    public Guid ScriptId { get; set; } = Guid.NewGuid();
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public List<string> Tags { get; set; } = [];
    public string ThumbnailText { get; set; } = string.Empty;
    public List<string> SEOKeywords { get; set; } = [];
    public string DurationEstimate { get; set; } = string.Empty;
    public string NarrationText { get; set; } = string.Empty;
    public List<Character> Characters { get; set; } = [];
    public List<SceneDescription> Scenes { get; set; } = [];
    public string VisualArtStyle { get; set; } = string.Empty;
    public string Niche { get; set; } = string.Empty;
    public string Language { get; set; } = string.Empty;
    public MoodKeyword OverallMood { get; set; }
    public DateTime GeneratedAt { get; set; } = DateTime.UtcNow;
}
