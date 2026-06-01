namespace SharedLibrary.Models.Database;

/// <summary>
/// Script version entity - NEVER overwrite, always create new version.
/// Master script is English, then translated to other languages.
/// </summary>
public class ScriptVersionEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid JobId { get; set; }
    
    // ══════════════════════════════════════════════════════════════════════════
    // VERSION INFO
    // ══════════════════════════════════════════════════════════════════════════
    
    /// <summary>Version number (1, 2, 3...)</summary>
    public int VersionNumber { get; set; } = 1;
    
    /// <summary>Whether this is the active version</summary>
    public bool IsActive { get; set; } = true;
    
    // ══════════════════════════════════════════════════════════════════════════
    // SCRIPT CONTENT
    // ══════════════════════════════════════════════════════════════════════════
    
    /// <summary>Video title</summary>
    public string Title { get; set; } = string.Empty;
    
    /// <summary>Video description</summary>
    public string Description { get; set; } = string.Empty;
    
    /// <summary>Full narration text</summary>
    public string NarrationText { get; set; } = string.Empty;
    
    /// <summary>Tags (comma-separated)</summary>
    public string Tags { get; set; } = string.Empty;
    
    /// <summary>Thumbnail text overlay</summary>
    public string ThumbnailText { get; set; } = string.Empty;
    
    /// <summary>SEO keywords</summary>
    public string SeoKeywords { get; set; } = string.Empty;
    
    /// <summary>Scene breakdown (JSON)</summary>
    public string? ScenesJson { get; set; }
    
    /// <summary>Word count</summary>
    public int WordCount { get; set; }
    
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
    // AI GENERATION CONTEXT
    // ══════════════════════════════════════════════════════════════════════════
    
    /// <summary>AI model used (e.g., "gpt-4o", "claude-3-opus")</summary>
    public string? AiModel { get; set; }
    
    /// <summary>Generation prompt used</summary>
    public string? GenerationPrompt { get; set; }
    
    /// <summary>Generation cost (USD)</summary>
    public decimal? GenerationCostUsd { get; set; }
    
    /// <summary>Tokens used for generation</summary>
    public int? TokensUsed { get; set; }
    
    // ══════════════════════════════════════════════════════════════════════════
    // TIMESTAMPS
    // ══════════════════════════════════════════════════════════════════════════
    
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    
    // ══════════════════════════════════════════════════════════════════════════
    // NAVIGATION
    // ══════════════════════════════════════════════════════════════════════════
    
    public PipelineJob? Job { get; set; }
}
