using SharedLibrary.Enums;
using SharedLibrary.Models.Database;

namespace SharedLibrary.Interfaces;

/// <summary>
/// Universal stage executor interface - every stage MUST support these operations.
/// Core principle: "Human decides → System executes → Human reviews only when needed"
/// </summary>
public interface IPipelineStageExecutor
{
    /// <summary>Stage name (Script, Translation, Voice, Video, Review, Upload)</summary>
    PipelineStage Stage { get; }
    
    /// <summary>Execute the stage for a specific language job.</summary>
    Task<StageExecutionResult> ExecuteAsync(StageExecutionContext context, CancellationToken ct = default);
    
    /// <summary>Regenerate stage output with feedback.</summary>
    Task<StageExecutionResult> RegenerateWithFeedbackAsync(StageExecutionContext context, string feedback, CancellationToken ct = default);
    
    /// <summary>Check if this stage can be skipped for the given language.</summary>
    bool CanSkip(Language language, Guid jobId);
    
    /// <summary>Check if this stage requires approval before proceeding.</summary>
    bool RequiresApproval { get; }
    
    /// <summary>Validate stage prerequisites are met.</summary>
    Task<bool> ValidatePrerequisitesAsync(Guid languageJobId, CancellationToken ct = default);
}

/// <summary>
/// Context for stage execution.
/// </summary>
public class StageExecutionContext
{
    public Guid JobId { get; set; }
    public Guid LanguageJobId { get; set; }
    public Language Language { get; set; }
    public string LanguageCode { get; set; } = string.Empty;
    public bool IsPrimaryLanguage { get; set; }
    public bool IsRetry { get; set; }
    public int AttemptNumber { get; set; } = 1;
    public int RetryDelaySeconds { get; set; }
    public string? RetryReason { get; set; }
    public string? CustomPrompt { get; set; }
    public Dictionary<string, object> Metadata { get; set; } = new();
}

/// <summary>
/// Result of stage execution.
/// </summary>
public class StageExecutionResult
{
    public bool Success { get; set; }
    public StageStatus ResultStatus { get; set; }
    public string? ErrorCode { get; set; }
    public string? ErrorMessage { get; set; }
    public bool IsRetryable { get; set; }
    public int SuggestedRetryDelaySeconds { get; set; }
    public decimal? CostUsd { get; set; }
    public int? TokensConsumed { get; set; }
    public int? CharactersProcessed { get; set; }
    public Dictionary<string, object> OutputData { get; set; } = new();
    
    public static StageExecutionResult Succeeded(decimal? cost = null, Dictionary<string, object>? outputData = null, int? charactersProcessed = null) => new()
    {
        Success = true,
        ResultStatus = StageStatus.Completed,
        CostUsd = cost,
        OutputData = outputData ?? new(),
        CharactersProcessed = charactersProcessed
    };
    
    public static StageExecutionResult Failed(string errorCode, string errorMessage, bool isRetryable = true, int retryDelay = 60) => new()
    {
        Success = false,
        ResultStatus = isRetryable ? StageStatus.Retrying : StageStatus.Failed,
        ErrorCode = errorCode,
        ErrorMessage = errorMessage,
        IsRetryable = isRetryable,
        SuggestedRetryDelaySeconds = retryDelay
    };
    
    public static StageExecutionResult Skipped() => new()
    {
        Success = true,
        ResultStatus = StageStatus.Skipped
    };
    
    public static StageExecutionResult AwaitingEdit() => new()
    {
        Success = true,
        ResultStatus = StageStatus.AwaitingEdit
    };
}
