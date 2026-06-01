using SharedLibrary.Enums;
using SharedLibrary.Models.Database;

namespace SharedLibrary.Interfaces;

/// <summary>
/// Provenance tracking service - tracks all human and system actions.
/// Maintains complete audit trail for compliance and debugging.
/// </summary>
public interface IProvenanceService
{
    /// <summary>Record a system action (AI generation, automatic retry, etc.).</summary>
    Task RecordSystemActionAsync(ProvenanceEntry entry, CancellationToken ct = default);
    
    /// <summary>Record a human action (edit, approval, feedback, etc.).</summary>
    Task RecordHumanActionAsync(ProvenanceEntry entry, CancellationToken ct = default);
    
    /// <summary>Get the audit trail for a job.</summary>
    Task<List<ProvenanceEntry>> GetJobHistoryAsync(Guid jobId, CancellationToken ct = default);
    
    /// <summary>Get the audit trail for a specific language job.</summary>
    Task<List<ProvenanceEntry>> GetLanguageJobHistoryAsync(Guid languageJobId, CancellationToken ct = default);
    
    /// <summary>Generate human involvement summary for a job.</summary>
    Task<HumanInvolvementSummary> GetHumanInvolvementSummaryAsync(Guid jobId, CancellationToken ct = default);
}

/// <summary>
/// Provenance entry for audit trail.
/// </summary>
public class ProvenanceEntry
{
    public Guid JobId { get; set; }
    public Guid? LanguageJobId { get; set; }
    public Language? Language { get; set; }
    public string LanguageCode { get; set; } = string.Empty;
    public PipelineStage? Stage { get; set; }
    public ProvenanceAction Action { get; set; }
    public string Description { get; set; } = string.Empty;
    public string? FieldModified { get; set; }
    public string? OldValue { get; set; }
    public string? NewValue { get; set; }
    public bool IsHumanAction { get; set; }
    public string? UserId { get; set; }
    public string? UserName { get; set; }
    public string? IpAddress { get; set; }
    public string? UserAgent { get; set; }
    public TimeSpan? ReviewDuration { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Dictionary<string, object> Metadata { get; set; } = new();
}

/// <summary>
/// Types of provenance actions.
/// </summary>
public enum ProvenanceAction
{
    // System actions
    JobCreated = 0,
    StageStarted = 1,
    StageCompleted = 2,
    StageFailed = 3,
    StageRetried = 4,
    StageSkipped = 5,
    VersionCreated = 6,
    AutoApproved = 7,
    
    // Human actions
    ContentEdited = 100,
    FeedbackProvided = 101,
    ContentApproved = 102,
    ContentRejected = 103,
    ManualRetryTriggered = 104,
    VersionRestored = 105,
    SettingsChanged = 106,
    ReviewSuggestionAccepted = 107,
    ReviewSuggestionRejected = 108,
    
    // Approval gates
    PrimaryLanguageApproved = 200,
    SecondaryLanguageTriggered = 201,
    UploadApproved = 202,
    UploadRejected = 203
}

/// <summary>
/// Summary of human involvement in a job.
/// </summary>
public class HumanInvolvementSummary
{
    public Guid JobId { get; set; }
    public int TotalHumanActions { get; set; }
    public int EditsCount { get; set; }
    public int ApprovalsCount { get; set; }
    public int RejectionsCount { get; set; }
    public int FeedbackCount { get; set; }
    public int ManualRetriesCount { get; set; }
    public TimeSpan TotalReviewTime { get; set; }
    public Dictionary<Language, int> ActionsByLanguage { get; set; } = new();
    public Dictionary<PipelineStage, int> ActionsByStage { get; set; } = new();
    public List<ProvenanceEntry> RecentActions { get; set; } = [];
    public double AutomationRate { get; set; }
}
