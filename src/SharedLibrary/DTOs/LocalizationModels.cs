namespace SharedLibrary.DTOs;

/// <summary>
/// Request for localizing content to a specific language.
/// </summary>
public class LocalizationRequest
{
    public string? Title { get; set; }
    public string? Description { get; set; }
    public string? NarrationText { get; set; }
    /// <summary>Tags as comma-separated string (matching ScriptVersionEntity storage format)</summary>
    public string? Tags { get; set; }
    public string? ThumbnailText { get; set; }
    public string? ScenesJson { get; set; }
    public string TargetLanguage { get; set; } = string.Empty;
    public string? TargetLanguageCode { get; set; }
    public string? CustomPrompt { get; set; }
    public bool LocalizationMode { get; set; } = true;
}

/// <summary>
/// Localization result from translation service.
/// </summary>
public class LocalizationResult
{
    public string TranslatedTitle { get; set; } = string.Empty;
    public string TranslatedDescription { get; set; } = string.Empty;
    public string TranslatedNarration { get; set; } = string.Empty;
    public List<string> TranslatedTags { get; set; } = [];
    public string? TranslatedThumbnailText { get; set; }
    public string? TranslatedScenesJson { get; set; }
    public string Language { get; set; } = string.Empty;
    public string LanguageCode { get; set; } = string.Empty;
    public int CharactersProcessed { get; set; }
    public decimal TranslationCostUsd { get; set; }
}
