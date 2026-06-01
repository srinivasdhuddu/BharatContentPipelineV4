using SharedLibrary.Enums;

namespace SharedLibrary.Models.Database;

/// <summary>
/// Translation version entity - NEVER overwrite, always create new version.
/// Per-language translation with full provenance.
/// </summary>
public class TranslationVersionEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid LanguageJobId { get; set; }
    public Guid ScriptVersionId { get; set; }
    
    // ══════════════════════════════════════════════════════════════════════════
    // VERSION INFO
    // ══════════════════════════════════════════════════════════════════════════
    
    /// <summary>Version number (1, 2, 3...)</summary>
    public int VersionNumber { get; set; } = 1;
    
    /// <summary>Whether this is the active version</summary>
    public bool IsActive { get; set; } = true;
    
    // ══════════════════════════════════════════════════════════════════════════
    // TRANSLATION CONTENT
    // ══════════════════════════════════════════════════════════════════════════
    
    /// <summary>Translated title</summary>
    public string TranslatedTitle { get; set; } = string.Empty;
    
    /// <summary>Translated description</summary>
    public string TranslatedDescription { get; set; } = string.Empty;
    
    /// <summary>Translated narration text</summary>
    public string TranslatedNarration { get; set; } = string.Empty;
    
    /// <summary>Translated tags (comma-separated)</summary>
    public string TranslatedTags { get; set; } = string.Empty;
    
    /// <summary>Translated thumbnail text</summary>
    public string TranslatedThumbnailText { get; set; } = string.Empty;
    
    /// <summary>Translated scenes JSON (from script)</summary>
    public string? TranslatedScenesJson { get; set; }
    
    /// <summary>Word count of translated content</summary>
    public int WordCount { get; set; }
    
    /// <summary>Character count of translated content</summary>
    public int CharacterCount { get; set; }
    
    /// <summary>Characters translated from source</summary>
    public int? CharactersTranslated { get; set; }
    
    // ══════════════════════════════════════════════════════════════════════════
    // PROVENANCE
    // ══════════════════════════════════════════════════════════════════════════
    
    /// <summary>Whether this version was created by human edit</summary>
    public bool IsManualEdit { get; set; }
    
    /// <summary>User/system that created this version</summary>
    public string? CreatedBy { get; set; }
    
    /// <summary>Reason for creating new version</summary>
    public string? ChangeReason { get; set; }
    
    /// <summary>Reference to previous version</summary>
    public Guid? PreviousVersionId { get; set; }
    
    // ══════════════════════════════════════════════════════════════════════════
    // TRANSLATION CONTEXT
    // ══════════════════════════════════════════════════════════════════════════
    
    /// <summary>Translation service used (e.g., "Azure", "DeepL", "Manual")</summary>
    public string? TranslationService { get; set; }
    
    /// <summary>Translation cost (USD)</summary>
    public decimal? TranslationCostUsd { get; set; }
    
    /// <summary>Source characters processed</summary>
    public int? SourceCharacters { get; set; }
    
    // ══════════════════════════════════════════════════════════════════════════
    // QUALITY METRICS
    // ══════════════════════════════════════════════════════════════════════════
    
    /// <summary>Translation confidence score (0-100)</summary>
    public int? ConfidenceScore { get; set; }
    
    /// <summary>Whether translation was reviewed by human</summary>
    public bool IsHumanReviewed { get; set; }
    
    /// <summary>Quality issues detected (JSON array)</summary>
    public string? QualityIssuesJson { get; set; }
    
    // ══════════════════════════════════════════════════════════════════════════
    // TIMESTAMPS
    // ══════════════════════════════════════════════════════════════════════════
    
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    
    // ══════════════════════════════════════════════════════════════════════════
    // NAVIGATION
    // ══════════════════════════════════════════════════════════════════════════
    
    public LanguageJobEntity? LanguageJob { get; set; }
    public ScriptVersionEntity? ScriptVersion { get; set; }
}
