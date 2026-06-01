using SharedLibrary.Enums;

namespace SharedLibrary.Models.Database;

/// <summary>
/// Per-language pipeline tracking entity - the CORE tracking table.
/// Each language = independent pipeline with its own stage statuses.
/// </summary>
public class LanguageJobEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid JobId { get; set; }
    public Language Language { get; set; }
    public string LanguageCode { get; set; } = string.Empty;
    
    // ══════════════════════════════════════════════════════════════════════════
    // STAGE STATUSES (each stage tracked independently)
    // ══════════════════════════════════════════════════════════════════════════
    
    public StageStatus ScriptStatus { get; set; } = StageStatus.Pending;
    public StageStatus TranslationStatus { get; set; } = StageStatus.Pending;
    public StageStatus VoiceStatus { get; set; } = StageStatus.Pending;
    public StageStatus VideoStatus { get; set; } = StageStatus.Pending;
    public StageStatus ReviewStatus { get; set; } = StageStatus.Pending;
    public StageStatus UploadStatus { get; set; } = StageStatus.Pending;
    
    // ══════════════════════════════════════════════════════════════════════════
    // RETRY TRACKING (per-stage retry system)
    // ══════════════════════════════════════════════════════════════════════════
    
    /// <summary>Current stage being retried (null if not retrying)</summary>
    public string? CurrentRetryStage { get; set; }
    
    /// <summary>Total retry count across all stages</summary>
    public int TotalRetryCount { get; set; }
    
    /// <summary>Retry count for current failing stage</summary>
    public int CurrentStageRetryCount { get; set; }
    
    /// <summary>Maximum retries allowed per stage</summary>
    public int MaxRetriesPerStage { get; set; } = 5;
    
    /// <summary>Last error message</summary>
    public string? LastErrorMessage { get; set; }
    
    /// <summary>Last error code (e.g., "429", "RATE_LIMIT")</summary>
    public string? LastErrorCode { get; set; }
    
    /// <summary>When to attempt next retry</summary>
    public DateTime? NextRetryAt { get; set; }
    
    /// <summary>Backoff delay in seconds for next retry</summary>
    public int RetryBackoffSeconds { get; set; }
    
    // ══════════════════════════════════════════════════════════════════════════
    // VERSION TRACKING
    // ══════════════════════════════════════════════════════════════════════════
    
    /// <summary>Current script version number</summary>
    public int CurrentScriptVersion { get; set; } = 1;
    
    /// <summary>Current translation version number</summary>
    public int CurrentTranslationVersion { get; set; } = 1;
    
    /// <summary>Current voice version number</summary>
    public int CurrentVoiceVersion { get; set; } = 1;
    
    /// <summary>Current video version number</summary>
    public int CurrentVideoVersion { get; set; } = 1;
    
    // ══════════════════════════════════════════════════════════════════════════
    // OUTPUT REFERENCES
    // ══════════════════════════════════════════════════════════════════════════
    
    /// <summary>Current outputs for this language job</summary>
    public Guid? CurrentOutputId { get; set; }
    
    // ══════════════════════════════════════════════════════════════════════════
    // UPLOAD SETTINGS
    // ══════════════════════════════════════════════════════════════════════════
    
    /// <summary>Whether to auto-upload after review passes</summary>
    public bool AutoUpload { get; set; } = true;
    
    /// <summary>Whether human has approved this for upload</summary>
    public bool IsApprovedForUpload { get; set; }
    
    /// <summary>Queue order for sequential execution (lower = process first)</summary>
    public int QueueOrder { get; set; } = 0;
    
    /// <summary>YouTube video ID after upload</summary>
    public string? YouTubeVideoId { get; set; }
    
    /// <summary>YouTube URL after upload</summary>
    public string? YouTubeUrl { get; set; }
    
    // ══════════════════════════════════════════════════════════════════════════
    // COMPUTED PROPERTIES
    // ══════════════════════════════════════════════════════════════════════════
    
    public bool HasFailures => 
        ScriptStatus == StageStatus.Failed ||
        TranslationStatus == StageStatus.Failed ||
        VoiceStatus == StageStatus.Failed ||
        VideoStatus == StageStatus.Failed ||
        ReviewStatus == StageStatus.Failed ||
        UploadStatus == StageStatus.Failed;
    
    public bool IsComplete => UploadStatus == StageStatus.Completed;
    
    public bool IsProcessing =>
        ScriptStatus == StageStatus.Processing ||
        TranslationStatus == StageStatus.Processing ||
        VoiceStatus == StageStatus.Processing ||
        VideoStatus == StageStatus.Processing ||
        ReviewStatus == StageStatus.Processing ||
        UploadStatus == StageStatus.Processing;
    
    public int ProgressPercent
    {
        get
        {
            int completed = 0;
            if (ScriptStatus == StageStatus.Completed) completed++;
            if (TranslationStatus == StageStatus.Completed) completed++;
            if (VoiceStatus == StageStatus.Completed) completed++;
            if (VideoStatus == StageStatus.Completed) completed++;
            if (ReviewStatus == StageStatus.Completed) completed++;
            if (UploadStatus == StageStatus.Completed) completed++;
            return (completed * 100) / 6;
        }
    }
    
    // ══════════════════════════════════════════════════════════════════════════
    // TIMESTAMPS
    // ══════════════════════════════════════════════════════════════════════════
    
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    
    // ══════════════════════════════════════════════════════════════════════════
    // NAVIGATION
    // ══════════════════════════════════════════════════════════════════════════
    
    public PipelineJob? Job { get; set; }
    public LanguageJobOutputEntity? CurrentOutput { get; set; }
    public List<LanguageJobOutputEntity> Outputs { get; set; } = [];
    public List<StageExecutionEntity> StageExecutions { get; set; } = [];
    public List<TranslationVersionEntity> TranslationVersions { get; set; } = [];
    public List<CostTrackingEntity> CostEntries { get; set; } = [];
}
