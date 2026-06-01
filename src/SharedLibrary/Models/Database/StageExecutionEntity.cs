using SharedLibrary.Enums;

namespace SharedLibrary.Models.Database;

/// <summary>
/// Tracks each stage execution attempt for debugging, retry logic, and audit.
/// One record per attempt = full execution history.
/// </summary>
public class StageExecutionEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid LanguageJobId { get; set; }
    
    // ══════════════════════════════════════════════════════════════════════════
    // STAGE IDENTIFICATION
    // ══════════════════════════════════════════════════════════════════════════
    
    /// <summary>Stage name: Script, Translation, Voice, Video, Review, Upload</summary>
    public string Stage { get; set; } = string.Empty;
    
    /// <summary>Attempt number for this stage (1, 2, 3...)</summary>
    public int AttemptNumber { get; set; } = 1;
    
    /// <summary>Execution status</summary>
    public StageStatus Status { get; set; } = StageStatus.Processing;
    
    // ══════════════════════════════════════════════════════════════════════════
    // TIMING
    // ══════════════════════════════════════════════════════════════════════════
    
    public DateTime StartedAt { get; set; } = DateTime.UtcNow;
    public DateTime? CompletedAt { get; set; }
    
    /// <summary>Duration in milliseconds</summary>
    public long? DurationMs { get; set; }
    
    // ══════════════════════════════════════════════════════════════════════════
    // ERROR TRACKING
    // ══════════════════════════════════════════════════════════════════════════
    
    /// <summary>Error code (e.g., "429", "RATE_LIMIT", "TIMEOUT")</summary>
    public string? ErrorCode { get; set; }
    
    /// <summary>Human-readable error message</summary>
    public string? ErrorMessage { get; set; }
    
    /// <summary>Full exception stack trace (for debugging)</summary>
    public string? StackTrace { get; set; }
    
    // ══════════════════════════════════════════════════════════════════════════
    // EXECUTION CONTEXT
    // ══════════════════════════════════════════════════════════════════════════
    
    /// <summary>Service that executed this stage (e.g., "AzureTranslation", "ElevenLabs")</summary> // LAW-6-FALLBACK-OK
    public string? ServiceName { get; set; }
    
    /// <summary>API endpoint called</summary>
    public string? ApiEndpoint { get; set; }
    
    /// <summary>Request payload hash or summary (for debugging, not full payload)</summary>
    public string? RequestSummary { get; set; }
    
    /// <summary>Response summary</summary>
    public string? ResponseSummary { get; set; }
    
    // ══════════════════════════════════════════════════════════════════════════
    // RETRY CONTEXT
    // ══════════════════════════════════════════════════════════════════════════
    
    /// <summary>Whether this was a retry attempt</summary>
    public bool IsRetry { get; set; }
    
    /// <summary>Retry delay used before this attempt (seconds)</summary>
    public int? RetryDelaySeconds { get; set; }
    
    /// <summary>Reason for retry (e.g., "Rate limit exceeded")</summary>
    public string? RetryReason { get; set; }
    
    // ══════════════════════════════════════════════════════════════════════════
    // COST TRACKING
    // ══════════════════════════════════════════════════════════════════════════
    
    /// <summary>API cost incurred for this execution (USD)</summary>
    public decimal? CostUsd { get; set; }
    
    /// <summary>Tokens consumed (for LLM/AI APIs)</summary>
    public int? TokensConsumed { get; set; }
    
    /// <summary>Characters processed (for translation/voice APIs)</summary>
    public int? CharactersProcessed { get; set; }
    
    // ══════════════════════════════════════════════════════════════════════════
    // LOGS
    // ══════════════════════════════════════════════════════════════════════════
    
    /// <summary>Execution logs (JSON array of log entries)</summary>
    public string? Logs { get; set; }
    
    // ══════════════════════════════════════════════════════════════════════════
    // NAVIGATION
    // ══════════════════════════════════════════════════════════════════════════
    
    public LanguageJobEntity? LanguageJob { get; set; }
}
