using SharedLibrary.Enums;
using SharedLibrary.Interfaces;
using SharedLibrary.Models.Database;

namespace OrchestratorService.Services.Core;

/// <summary>
/// Core Pipeline Orchestrator Service - handles queue-based execution.
/// Responsibilities:
/// - Detect next executable stage
/// - Execute stage automatically
/// - Handle retries with delay
/// - Resume failed jobs
/// - Skip completed stages
/// - Respect approval gates
/// </summary>
public interface IPipelineOrchestratorCore
{
    /// <summary>Start a new pipeline job for primary language.</summary>
    Task<Guid> StartPrimaryLanguagePipelineAsync(Guid jobId, Language primaryLanguage, CancellationToken ct = default);
    
    /// <summary>Trigger secondary language pipelines after primary approval (sequential execution).</summary>
    Task TriggerSecondaryLanguagesAsync(Guid jobId, CancellationToken ct = default);
    
    /// <summary>
    /// Process the next pending language in the sequential queue.
    /// Called after a language completes to trigger the next one.
    /// This ensures only ONE language runs at a time to prevent API throttling.
    /// </summary>
    Task ProcessNextPendingLanguageAsync(Guid jobId, CancellationToken ct = default);
    
    /// <summary>Execute the next pending stage for a language job.</summary>
    Task ExecuteNextStageAsync(Guid languageJobId, CancellationToken ct = default);
    
    /// <summary>Retry a failed stage with exponential backoff.</summary>
    Task RetryStageAsync(Guid languageJobId, PipelineStage stage, CancellationToken ct = default);
    
    /// <summary>Resume a paused or failed job from its current state.</summary>
    Task ResumeJobAsync(Guid jobId, CancellationToken ct = default);
    
    /// <summary>Get the next executable stage for a language job.</summary>
    Task<PipelineStage?> GetNextExecutableStageAsync(Guid languageJobId, CancellationToken ct = default);
    
    /// <summary>Check if all stages are complete for a language job.</summary>
    Task<bool> IsLanguageJobCompleteAsync(Guid languageJobId, CancellationToken ct = default);
    
    /// <summary>Check if primary language pipeline is complete and approved.</summary>
    Task<bool> IsPrimaryLanguageApprovedAsync(Guid jobId, CancellationToken ct = default);
    
    /// <summary>Process scheduled retries (called by background worker).</summary>
    Task ProcessScheduledRetriesAsync(CancellationToken ct = default);
}

/// <summary>
/// Settings for pipeline orchestration.
/// </summary>
public class PipelineOrchestratorSettings
{
    /// <summary>
    /// CRITICAL: When true, only ONE language executes at a time.
    /// This prevents API rate limiting (OpenAI, Azure TTS, etc.). // LAW-6-FALLBACK-OK
    /// Default: true (recommended for stability)
    /// </summary>
    public bool SequentialLanguageExecution { get; set; } = true;
    
    /// <summary>Maximum concurrent language jobs per pipeline job (when SequentialLanguageExecution=false).</summary>
    public int MaxConcurrentLanguages { get; set; } = 1;
    
    /// <summary>Maximum retries per stage before giving up.</summary>
    public int MaxRetriesPerStage { get; set; } = 5;
    
    /// <summary>Base delay for retry in seconds.</summary>
    public int BaseRetryDelaySeconds { get; set; } = 30;
    
    /// <summary>Maximum delay for retry in seconds.</summary>
    public int MaxRetryDelaySeconds { get; set; } = 3600;
    
    /// <summary>Interval for checking scheduled retries in seconds.</summary>
    public int RetryCheckIntervalSeconds { get; set; } = 30;
    
    /// <summary>Whether to auto-trigger secondary languages after primary approval.</summary>
    public bool AutoTriggerSecondaryLanguages { get; set; } = true;
    
    /// <summary>Whether to auto-upload after review passes.</summary>
    public bool AutoUploadAfterReview { get; set; } = false;
    
    /// <summary>Primary language (source of truth).</summary>
    public Language DefaultPrimaryLanguage { get; set; } = Language.Telugu;
}

/// <summary>
/// Result of pipeline stage execution for the orchestrator.
/// </summary>
public class OrchestratorStageResult
{
    public bool Success { get; set; }
    public PipelineStage Stage { get; set; }
    public StageStatus ResultStatus { get; set; }
    public bool RequiresApproval { get; set; }
    public bool ShouldRetry { get; set; }
    public int? RetryDelaySeconds { get; set; }
    public string? ErrorMessage { get; set; }
    public string? ErrorCode { get; set; }
    public DateTime? NextRetryAt { get; set; }
    
    public static OrchestratorStageResult Succeeded(PipelineStage stage, bool requiresApproval = false) => new()
    {
        Success = true,
        Stage = stage,
        ResultStatus = StageStatus.Completed,
        RequiresApproval = requiresApproval
    };
    
    public static OrchestratorStageResult RequiresUserAction(PipelineStage stage) => new()
    {
        Success = true,
        Stage = stage,
        ResultStatus = StageStatus.AwaitingEdit,
        RequiresApproval = true
    };
    
    public static OrchestratorStageResult ScheduledRetry(PipelineStage stage, int delaySeconds, string errorCode, string errorMessage) => new()
    {
        Success = false,
        Stage = stage,
        ResultStatus = StageStatus.Retrying,
        ShouldRetry = true,
        RetryDelaySeconds = delaySeconds,
        NextRetryAt = DateTime.UtcNow.AddSeconds(delaySeconds),
        ErrorCode = errorCode,
        ErrorMessage = errorMessage
    };
    
    public static OrchestratorStageResult PermanentFailure(PipelineStage stage, string errorCode, string errorMessage) => new()
    {
        Success = false,
        Stage = stage,
        ResultStatus = StageStatus.Failed,
        ShouldRetry = false,
        ErrorCode = errorCode,
        ErrorMessage = errorMessage
    };
}
