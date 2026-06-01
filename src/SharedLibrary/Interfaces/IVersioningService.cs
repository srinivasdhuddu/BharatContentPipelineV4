using SharedLibrary.Enums;
using SharedLibrary.Models.Database;

namespace SharedLibrary.Interfaces;

/// <summary>
/// Version control service - manages script and translation versions.
/// NEVER overwrites - always creates new versions.
/// </summary>
public interface IVersioningService
{
    /// <summary>Create a new script version.</summary>
    Task<ScriptVersionEntity> CreateScriptVersionAsync(CreateScriptVersionRequest request, CancellationToken ct = default);
    
    /// <summary>Create a new translation version.</summary>
    Task<TranslationVersionEntity> CreateTranslationVersionAsync(CreateTranslationVersionRequest request, CancellationToken ct = default);
    
    /// <summary>Get all script versions for a job.</summary>
    Task<List<ScriptVersionEntity>> GetScriptVersionsAsync(Guid jobId, CancellationToken ct = default);
    
    /// <summary>Get all translation versions for a language job.</summary>
    Task<List<TranslationVersionEntity>> GetTranslationVersionsAsync(Guid languageJobId, CancellationToken ct = default);
    
    /// <summary>Get the active script version for a job.</summary>
    Task<ScriptVersionEntity?> GetActiveScriptVersionAsync(Guid jobId, CancellationToken ct = default);
    
    /// <summary>Get the active translation version for a language job.</summary>
    Task<TranslationVersionEntity?> GetActiveTranslationVersionAsync(Guid languageJobId, CancellationToken ct = default);
    
    /// <summary>Set a specific version as active (without modifying it).</summary>
    Task SetActiveVersionAsync(Guid versionId, VersionType type, CancellationToken ct = default);
    
    /// <summary>Lock a script version (mark as final, no auto-modifications).</summary>
    Task LockScriptVersionAsync(Guid scriptVersionId, CancellationToken ct = default);
    
    /// <summary>Check if a script version is locked.</summary>
    Task<bool> IsScriptLockedAsync(Guid jobId, CancellationToken ct = default);
}

/// <summary>
/// Request to create a new script version.
/// </summary>
public class CreateScriptVersionRequest
{
    public Guid JobId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string NarrationText { get; set; } = string.Empty;
    public string Tags { get; set; } = string.Empty;
    public string ThumbnailText { get; set; } = string.Empty;
    public string SeoKeywords { get; set; } = string.Empty;
    public string? ScenesJson { get; set; }
    public bool IsManualEdit { get; set; }
    public string? CreatedBy { get; set; }
    public string? ChangeReason { get; set; }
    public string? AiModel { get; set; }
    public string? GenerationPrompt { get; set; }
    public decimal? GenerationCostUsd { get; set; }
    public int? TokensUsed { get; set; }
}

/// <summary>
/// Request to create a new translation version.
/// </summary>
public class CreateTranslationVersionRequest
{
    public Guid LanguageJobId { get; set; }
    public Guid ScriptVersionId { get; set; }
    public string TranslatedTitle { get; set; } = string.Empty;
    public string TranslatedDescription { get; set; } = string.Empty;
    public string TranslatedNarration { get; set; } = string.Empty;
    public string TranslatedTags { get; set; } = string.Empty;
    public string? TranslatedThumbnailText { get; set; }
    public string? TranslatedScenesJson { get; set; }
    public bool IsManualEdit { get; set; }
    public string? CreatedBy { get; set; }
    public string? ChangeReason { get; set; }
    public string? TranslationService { get; set; }
    public decimal? TranslationCostUsd { get; set; }
    public int? CharactersTranslated { get; set; }
}

/// <summary>
/// Version type enum.
/// </summary>
public enum VersionType
{
    Script = 0,
    Translation = 1
}
