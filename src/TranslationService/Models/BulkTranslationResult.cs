// Moved to SharedLibrary.Models. This file is now obsolete.

/// <summary>
/// Result of bulk translation containing all language variants.
/// </summary>
public class BulkTranslationResult
{
    /// <summary>
    /// Dictionary mapping language codes to their translated scripts.
    /// Key: Language code (e.g., "hi", "te", "ta")
    /// Value: The fully translated script for that language
    /// </summary>
    public Dictionary<string, TranslatedScript> Translations { get; set; } = new();

    /// <summary>
    /// Indicates whether all translations completed successfully.
    /// </summary>
    public bool IsSuccess => FailedLanguages.Count == 0;

    /// <summary>
    /// List of language codes that failed translation.
    /// </summary>
    public List<string> FailedLanguages { get; set; } = [];

    /// <summary>
    /// Timestamp when the bulk translation was completed.
    /// </summary>
    public DateTime CompletedAt { get; set; } = DateTime.UtcNow;
}
