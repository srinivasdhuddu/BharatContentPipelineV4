// Moved to SharedLibrary.Models. This file is now obsolete.

/// <summary>
/// Request model for translating content.
/// </summary>
public class TranslationRequest
{
    /// <summary>
    /// The text content to translate.
    /// </summary>
    public string SourceText { get; set; } = string.Empty;

    /// <summary>
    /// Source language code (e.g., "en" for English).
    /// </summary>
    public string SourceLanguage { get; set; } = SupportedLanguages.English;

    /// <summary>
    /// Target language code for translation (e.g., "hi" for Hindi).
    /// </summary>
    public string TargetLanguage { get; set; } = string.Empty;

    /// <summary>
    /// Type of content being translated (e.g., "script", "title", "description", "narration").
    /// </summary>
    public string ContentType { get; set; } = string.Empty;
}
