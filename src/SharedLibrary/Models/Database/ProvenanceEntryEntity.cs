namespace SharedLibrary.Models.Database;

/// <summary>
/// Provenance entry - tracks ALL human involvement for YouTube compliance.
/// This is CRITICAL for proving human oversight of AI-generated content.
/// </summary>
public class ProvenanceEntryEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid JobId { get; set; }
    public Guid? LanguageJobId { get; set; }
    
    // ══════════════════════════════════════════════════════════════════════════
    // IDENTIFICATION
    // ══════════════════════════════════════════════════════════════════════════
    
    /// <summary>Language code (null for job-level actions)</summary>
    public string? LanguageCode { get; set; }
    
    /// <summary>Stage where action occurred</summary>
    public string Stage { get; set; } = string.Empty;
    
    // ══════════════════════════════════════════════════════════════════════════
    // ACTION DETAILS
    // ══════════════════════════════════════════════════════════════════════════
    
    /// <summary>Action type (enum-like string for flexibility)</summary>
    /// <remarks>
    /// Examples:
    /// - SCRIPT_EDIT
    /// - TRANSLATION_EDIT
    /// - CONTENT_REVIEW
    /// - APPROVAL_GRANTED
    /// - APPROVAL_REJECTED
    /// - REGENERATION_REQUESTED
    /// - MANUAL_CORRECTION
    /// - QUALITY_CHECK
    /// - UPLOAD_AUTHORIZED
    /// </remarks>
    public string Action { get; set; } = string.Empty;
    
    /// <summary>Human-readable description of the action</summary>
    public string Description { get; set; } = string.Empty;
    
    /// <summary>Additional notes from the reviewer</summary>
    public string? Notes { get; set; }
    
    // ══════════════════════════════════════════════════════════════════════════
    // CHANGE TRACKING
    // ══════════════════════════════════════════════════════════════════════════
    
    /// <summary>Field that was modified (e.g., "title", "narration")</summary>
    public string? FieldModified { get; set; }
    
    /// <summary>Value before the change</summary>
    public string? OldValueJson { get; set; }
    
    /// <summary>Value after the change</summary>
    public string? NewValueJson { get; set; }
    
    /// <summary>Diff of the change (for large text)</summary>
    public string? DiffJson { get; set; }
    
    // ══════════════════════════════════════════════════════════════════════════
    // HUMAN INVOLVEMENT METRICS
    // ══════════════════════════════════════════════════════════════════════════
    
    /// <summary>User ID who performed the action</summary>
    public string? UserId { get; set; }
    
    /// <summary>Username for display</summary>
    public string? UserName { get; set; }
    
    /// <summary>Time spent on this action (seconds)</summary>
    public int? TimeSpentSeconds { get; set; }
    
    /// <summary>Review duration in seconds</summary>
    public int? ReviewDurationSeconds { get; set; }
    
    /// <summary>Whether this was a human action</summary>
    public bool IsHumanAction { get; set; }
    
    /// <summary>Metadata JSON</summary>
    public string? MetadataJson { get; set; }
    
    /// <summary>IP address (for audit)</summary>
    public string? IpAddress { get; set; }
    
    /// <summary>User agent (for audit)</summary>
    public string? UserAgent { get; set; }
    
    // ══════════════════════════════════════════════════════════════════════════
    // VERIFICATION
    // ══════════════════════════════════════════════════════════════════════════
    
    /// <summary>Whether action was verified/signed</summary>
    public bool IsVerified { get; set; }
    
    /// <summary>Digital signature hash (for tamper-proofing)</summary>
    public string? SignatureHash { get; set; }
    
    /// <summary>Reference to related provenance entries (for chains)</summary>
    public Guid? RelatedProvenanceId { get; set; }
    
    // ══════════════════════════════════════════════════════════════════════════
    // TIMESTAMPS
    // ══════════════════════════════════════════════════════════════════════════
    
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    
    // ══════════════════════════════════════════════════════════════════════════
    // NAVIGATION
    // ══════════════════════════════════════════════════════════════════════════
    
    public PipelineJob? Job { get; set; }
    public LanguageJobEntity? LanguageJob { get; set; }
}

/// <summary>
/// Provenance action types for type-safety.
/// </summary>
public static class ProvenanceActions
{
    // Script actions
    public const string ScriptGenerated = "SCRIPT_GENERATED";
    public const string ScriptEdited = "SCRIPT_EDITED";
    public const string ScriptApproved = "SCRIPT_APPROVED";
    public const string ScriptRejected = "SCRIPT_REJECTED";
    public const string ScriptRegenerated = "SCRIPT_REGENERATED";
    
    // Translation actions
    public const string TranslationGenerated = "TRANSLATION_GENERATED";
    public const string TranslationEdited = "TRANSLATION_EDITED";
    public const string TranslationApproved = "TRANSLATION_APPROVED";
    public const string TranslationRejected = "TRANSLATION_REJECTED";
    
    // Voice actions
    public const string VoiceGenerated = "VOICE_GENERATED";
    public const string VoiceRegenerated = "VOICE_REGENERATED";
    public const string VoiceApproved = "VOICE_APPROVED";
    
    // Video actions
    public const string VideoGenerated = "VIDEO_GENERATED";
    public const string VideoRegenerated = "VIDEO_REGENERATED";
    public const string VideoApproved = "VIDEO_APPROVED";
    
    // Review actions
    public const string ContentReviewed = "CONTENT_REVIEWED";
    public const string ReviewPassed = "REVIEW_PASSED";
    public const string ReviewFailed = "REVIEW_FAILED";
    public const string IssueResolved = "ISSUE_RESOLVED";
    
    // Upload actions
    public const string UploadAuthorized = "UPLOAD_AUTHORIZED";
    public const string UploadCompleted = "UPLOAD_COMPLETED";
    public const string UploadFailed = "UPLOAD_FAILED";
    
    // Quality actions
    public const string QualityCheckPassed = "QUALITY_CHECK_PASSED";
    public const string QualityCheckFailed = "QUALITY_CHECK_FAILED";
    public const string ManualCorrection = "MANUAL_CORRECTION";
}
