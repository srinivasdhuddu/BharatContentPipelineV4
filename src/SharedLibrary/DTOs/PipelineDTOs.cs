using SharedLibrary.Enums;

namespace SharedLibrary.DTOs;

// ═══════════════════════════════════════════════════════════════════════════════════════════
// JOB CREATION DTOs (CreateJobRequest is in CreateJobRequest.cs)
// ═══════════════════════════════════════════════════════════════════════════════════════════

/// <summary>
/// Response after job creation.
/// </summary>
public record CreateJobResponse
{
    public Guid JobId { get; init; }
    public string Topic { get; init; } = string.Empty;
    public int LanguageCount { get; init; }
    public DurationEstimate Estimates { get; init; } = new();
}

/// <summary>
/// Duration-based estimates for the job.
/// </summary>
public record DurationEstimate
{
    /// <summary>Target duration in minutes.</summary>
    public int DurationMinutes { get; init; }
    
    /// <summary>Estimated word count for narration.</summary>
    public int EstimatedWordCount { get; init; }
    
    /// <summary>Estimated number of scenes.</summary>
    public int EstimatedSceneCount { get; init; }
    
    /// <summary>Estimated total cost in USD.</summary>
    public decimal EstimatedCostUsd { get; init; }
    
    /// <summary>Estimated processing time in minutes.</summary>
    public int EstimatedProcessingMinutes { get; init; }
}

// ═══════════════════════════════════════════════════════════════════════════════════════════
// JOB STATUS DTOs
// ═══════════════════════════════════════════════════════════════════════════════════════════

/// <summary>
/// Complete job status response with all language jobs.
/// </summary>
public record JobDetailResponse
{
    public Guid JobId { get; init; }
    public string Topic { get; init; } = string.Empty;
    public Niche Niche { get; init; }
    public string ToneStyle { get; init; } = string.Empty;
    public int DurationMinutes { get; init; }
    public JobStatus Status { get; init; }
    public string? ErrorMessage { get; init; }
    public DateTime CreatedAt { get; init; }
    public DateTime UpdatedAt { get; init; }
    
    /// <summary>The primary language for this job (the one that has the original script).</summary>
    public Language? PrimaryLanguage { get; init; }
    
    /// <summary>Master English script.</summary>
    public ScriptDto? Script { get; init; }
    
    /// <summary>Per-language pipeline jobs.</summary>
    public List<LanguageJobDto> LanguageJobs { get; init; } = [];
    
    /// <summary>Overall progress percentage.</summary>
    public int OverallProgressPercent { get; init; }
    
    /// <summary>Total estimated cost.</summary>
    public decimal TotalEstimatedCostUsd { get; init; }
    
    /// <summary>Total actual cost incurred.</summary>
    public decimal TotalActualCostUsd { get; init; }
    
    /// <summary>Count of human interventions across all languages.</summary>
    public int TotalHumanActions { get; init; }
}

/// <summary>
/// Master script DTO.
/// </summary>
public record ScriptDto
{
    public Guid Id { get; init; }
    public string Title { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public string NarrationText { get; init; } = string.Empty;
    public List<string> Tags { get; init; } = [];
    public string ThumbnailText { get; init; } = string.Empty;
    public int WordCount { get; init; }
    public int Version { get; init; }
    public bool IsEdited { get; init; }
}

/// <summary>
/// Per-language job status DTO.
/// </summary>
public record LanguageJobDto
{
    public Guid Id { get; init; }
    public Guid JobId { get; init; }
    public Language Language { get; init; }
    public string LanguageCode { get; init; } = string.Empty;
    public string LanguageName { get; init; } = string.Empty;
    
    // Stage statuses
    public StageStatusDto Script { get; init; } = new();
    public StageStatusDto Translation { get; init; } = new();
    public StageStatusDto Voice { get; init; } = new();
    public StageStatusDto Video { get; init; } = new();
    public StageStatusDto Review { get; init; } = new();
    public StageStatusDto Upload { get; init; } = new();
    
    // Current state
    public string CurrentStageName { get; init; } = string.Empty;
    public string StatusText { get; init; } = string.Empty;
    public int ProgressPercent { get; init; }
    public bool HasFailures { get; init; }
    public bool IsComplete { get; init; }
    public bool IsProcessing { get; init; }
    
    // Outputs availability
    public OutputsAvailability Outputs { get; init; } = new();
    
    // Translation content (for non-English languages)
    public TranslatedContentDto? TranslatedContent { get; init; }
    
    // Costs
    public CostSummary Costs { get; init; } = new();
    
    // Review status
    public ReviewSummaryDto? ReviewSummary { get; init; }
    
    // Human actions
    public int HumanActionCount { get; init; }
    public int CurrentVersion { get; init; }
    
    // Upload settings
    public bool AutoUpload { get; init; }
    public bool IsApproved { get; init; }
    public string? YouTubeUrl { get; init; }
}

/// <summary>
/// Translated content for non-English languages.
/// </summary>
public record TranslatedContentDto
{
    public string Title { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public string NarrationText { get; init; } = string.Empty;
    public List<string> Tags { get; init; } = [];
    public string? ThumbnailText { get; init; }
    public int Version { get; init; }
}

/// <summary>
/// Individual stage status DTO.
/// </summary>
public record StageStatusDto
{
    public StageStatus Status { get; init; }
    public string StatusName { get; init; } = string.Empty;
    public int RetryCount { get; init; }
    public int MaxRetries { get; init; }
    public string? ErrorMessage { get; init; }
    public string? ErrorCode { get; init; }
    public DateTime? NextRetryAt { get; init; }
    public int? SecondsUntilRetry { get; init; }
    public DateTime? StartedAt { get; init; }
    public DateTime? CompletedAt { get; init; }
    public long? DurationMs { get; init; }
    public bool CanRetry { get; init; }
    public bool ManualOverride { get; init; }
}

/// <summary>
/// Summary of available outputs.
/// </summary>
public record OutputsAvailability
{
    public bool HasTitle { get; init; }
    public bool HasDescription { get; init; }
    public bool HasNarration { get; init; }
    public bool HasTags { get; init; }
    public bool HasVoiceAudio { get; init; }
    public bool HasVideo { get; init; }
    public bool HasThumbnail { get; init; }
    
    public string? VoiceAudioUrl { get; init; }
    public string? VideoUrl { get; init; }
    public string? ThumbnailUrl { get; init; }
    public double? VoiceDurationSec { get; init; }
    public double? VideoDurationSec { get; init; }
}

/// <summary>
/// Cost summary for a language job.
/// </summary>
public record CostSummary
{
    public decimal TranslationCostUsd { get; init; }
    public decimal VoiceCostUsd { get; init; }
    public decimal VideoCostUsd { get; init; }
    public decimal TotalEstimatedUsd { get; init; }
    public decimal ActualCostUsd { get; init; }
}

/// <summary>
/// Review summary for display.
/// </summary>
public record ReviewSummaryDto
{
    public ReviewResult OverallResult { get; init; }
    public string OverallResultName { get; init; } = string.Empty;
    public int TotalChecks { get; init; }
    public int PassedChecks { get; init; }
    public int WarningChecks { get; init; }
    public int ErrorChecks { get; init; }
    public int UnresolvedIssues { get; init; }
    public bool IsApprovedForUpload { get; init; }
    public List<ReviewItemDto> Items { get; init; } = [];
}

/// <summary>
/// Individual review item for display.
/// </summary>
public record ReviewItemDto
{
    public string Field { get; init; } = string.Empty;
    public ReviewResult Result { get; init; }
    public string ResultName { get; init; } = string.Empty;
    public string? Message { get; init; }
    public string? SuggestedFix { get; init; }
    public bool SuggestionAccepted { get; init; }
    public bool ManuallyResolved { get; init; }
}

// ═══════════════════════════════════════════════════════════════════════════════════════════
// ACTION DTOs
// ═══════════════════════════════════════════════════════════════════════════════════════════

/// <summary>
/// Request to retry a specific stage for a language.
/// </summary>
public record RetryStageRequest
{
    public Guid JobId { get; init; }
    public Language Language { get; init; }
    public PipelineStage Stage { get; init; }
}

/// <summary>
/// Request to retry all failed stages for a language.
/// </summary>
public record RetryLanguageRequest
{
    public Guid JobId { get; init; }
    public Language Language { get; init; }
}

/// <summary>
/// Request to bulk retry multiple languages.
/// </summary>
public record BulkRetryRequest
{
    public Guid JobId { get; init; }
    public List<Language> Languages { get; init; } = [];
    public bool RetryAllFailed { get; init; }
}

/// <summary>
/// Request to edit content for a language.
/// </summary>
public record EditContentRequest
{
    public Guid JobId { get; init; }
    public Language Language { get; init; }
    public string? Title { get; init; }
    public string? Description { get; init; }
    public string? NarrationText { get; init; }
    public List<string>? Tags { get; init; }
    public string? ChangeNote { get; init; }
}

/// <summary>
/// Request to edit the master script.
/// </summary>
public record EditScriptRequest
{
    public Guid JobId { get; init; }
    public string? Title { get; init; }
    public string? Description { get; init; }
    public string? NarrationText { get; init; }
    public List<string>? Tags { get; init; }
    public string? ThumbnailText { get; init; }
    public string? ChangeNote { get; init; }
}

/// <summary>
/// Request to regenerate a stage.
/// </summary>
public record RegenerateStageRequest
{
    public Guid JobId { get; init; }
    public Language Language { get; init; }
    public PipelineStage Stage { get; init; }
    public string? CustomPrompt { get; init; }
}

/// <summary>
/// Request to approve/reject review suggestions.
/// </summary>
public record ReviewActionRequest
{
    public Guid JobId { get; init; }
    public Language Language { get; init; }
    public List<ReviewSuggestionAction> Actions { get; init; } = [];
}

/// <summary>
/// Action for a single review suggestion.
/// </summary>
public record ReviewSuggestionAction
{
    public string Field { get; init; } = string.Empty;
    public bool AcceptSuggestion { get; init; }
    public string? ManualFix { get; init; }
}

/// <summary>
/// Request to approve content for upload.
/// </summary>
public record ApproveUploadRequest
{
    public Guid JobId { get; init; }
    public List<Language>? Languages { get; init; } // null = all
    public bool ImmediateUpload { get; init; }
}

/// <summary>
/// Request to manually upload a language.
/// </summary>
public record ManualUploadRequest
{
    public Guid JobId { get; init; }
    public Language Language { get; init; }
}

/// <summary>
/// Request to set auto-upload preference for a language.
/// </summary>
public record SetAutoUploadRequest
{
    public bool AutoUpload { get; init; }
}

/// <summary>
/// Response from setting auto-upload preference.
/// </summary>
public record SetAutoUploadResponse
{
    public bool AutoUpload { get; init; }
    public required string Message { get; init; }
    
    /// <summary>If true, the channel is properly configured for automatic upload.</summary>
    public bool ChannelConfigured { get; init; }
    
    /// <summary>Channel name if configured, otherwise instructions.</summary>
    public string? ChannelName { get; init; }
    
    /// <summary>If not configured, what fields are missing.</summary>
    public List<string>? MissingConfig { get; init; }
}

/// <summary>
/// Channel configuration status for a language.
/// </summary>
public record ChannelConfigStatus
{
    public required string Language { get; init; }
    public required string LanguageName { get; init; }
    public bool IsConfigured { get; init; }
    public string? ChannelId { get; init; }
    public string? ChannelName { get; init; }
    public bool HasOAuthToken { get; init; }
    public List<string> MissingFields { get; init; } = [];
}

/// <summary>
/// Request to save a YouTube URL after manual upload.
/// This marks the language as uploaded and starts content policy monitoring.
/// </summary>
public record SaveManualUploadRequest
{
    public required string YouTubeUrl { get; init; }
}

/// <summary>
/// Response from saving manual upload URL.
/// </summary>
public record SaveManualUploadResponse
{
    public required string YouTubeUrl { get; init; }
    public required string YouTubeVideoId { get; init; }
    public required string MonitoringStatus { get; init; }
    public DateTime? NextPolicyCheckAt { get; init; }
}

/// <summary>
/// Request to trigger automatic upload for approved languages.
/// </summary>
public record TriggerUploadRequest
{
    public List<Language>? Languages { get; init; } // null = all approved languages
}

// ═══════════════════════════════════════════════════════════════════════════════════════════
// VERSION HISTORY DTOs
// ═══════════════════════════════════════════════════════════════════════════════════════════

/// <summary>
/// Version history for a language.
/// </summary>
public record VersionHistoryResponse
{
    public Guid JobId { get; init; }
    public Language Language { get; init; }
    public List<ContentVersionDto> Versions { get; init; } = [];
}

/// <summary>
/// Single version entry.
/// </summary>
public record ContentVersionDto
{
    public Guid Id { get; init; }
    public int VersionNumber { get; init; }
    public string ContentType { get; init; } = string.Empty;
    public string Source { get; init; } = string.Empty;
    public string CreatedBy { get; init; } = string.Empty;
    public DateTime CreatedAt { get; init; }
    public string? ChangeNote { get; init; }
    public bool IsActive { get; init; }
}

/// <summary>
/// Request to restore a previous version.
/// </summary>
public record RestoreVersionRequest
{
    public Guid JobId { get; init; }
    public Language Language { get; init; }
    public Guid VersionId { get; init; }
}

// ═══════════════════════════════════════════════════════════════════════════════════════════
// HUMAN ACTIONS DTOs
// ═══════════════════════════════════════════════════════════════════════════════════════════

/// <summary>
/// Human action history for a job.
/// </summary>
public record HumanActionsResponse
{
    public Guid JobId { get; init; }
    public int TotalCount { get; init; }
    public List<HumanActionDto> Actions { get; init; } = [];
}

/// <summary>
/// Single human action entry.
/// </summary>
public record HumanActionDto
{
    public Guid Id { get; init; }
    public string ActionType { get; init; } = string.Empty;
    public string? Stage { get; init; }
    public Language? Language { get; init; }
    public string Description { get; init; } = string.Empty;
    public string PerformedBy { get; init; } = string.Empty;
    public DateTime PerformedAt { get; init; }
}
