using SharedLibrary.Enums;
using SharedLibrary.Models.Database;

namespace SharedLibrary.Interfaces;

/// <summary>
/// Cost tracking service - tracks costs per language and per stage.
/// </summary>
public interface ICostTrackingService
{
    /// <summary>Record a cost for a specific stage execution.</summary>
    Task RecordCostAsync(CostEntry entry, CancellationToken ct = default);
    
    /// <summary>Get total cost for a job.</summary>
    Task<JobCostSummary> GetJobCostSummaryAsync(Guid jobId, CancellationToken ct = default);
    
    /// <summary>Get cost breakdown for a specific language.</summary>
    Task<LanguageCostSummary> GetLanguageCostSummaryAsync(Guid languageJobId, CancellationToken ct = default);
}

/// <summary>
/// Cost entry for tracking.
/// </summary>
public class CostEntry
{
    public Guid JobId { get; set; }
    public Guid LanguageJobId { get; set; }
    public Language Language { get; set; }
    public PipelineStage Stage { get; set; }
    public CostCategory Category { get; set; }
    public string ServiceName { get; set; } = string.Empty;
    public decimal AmountUsd { get; set; }
    public int? UnitsConsumed { get; set; }
    public string? UnitType { get; set; } // Tokens, Characters, Seconds, etc.
    public bool IsRetry { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Dictionary<string, object> Metadata { get; set; } = new();
}

/// <summary>
/// Cost categories.
/// </summary>
public enum CostCategory
{
    Script = 0,
    Translation = 1,
    Voice = 2,
    Video = 3,
    Storage = 4,
    Bandwidth = 5,
    Review = 6,
    Other = 99
}

/// <summary>
/// Job-level cost summary.
/// </summary>
public class JobCostSummary
{
    public Guid JobId { get; set; }
    public decimal TotalCostUsd { get; set; }
    public decimal ScriptCostUsd { get; set; }
    public decimal TranslationCostUsd { get; set; }
    public decimal VoiceCostUsd { get; set; }
    public decimal VideoCostUsd { get; set; }
    public decimal StorageCostUsd { get; set; }
    public decimal RetryCostUsd { get; set; }
    public decimal OtherCostUsd { get; set; }
    public Dictionary<Language, decimal> CostByLanguage { get; set; } = new();
    public Dictionary<PipelineStage, decimal> CostByStage { get; set; } = new();
    public List<CostEntry> RecentCosts { get; set; } = [];
}

/// <summary>
/// Language-level cost summary.
/// </summary>
public class LanguageCostSummary
{
    public Guid LanguageJobId { get; set; }
    public Language Language { get; set; }
    public decimal TotalCostUsd { get; set; }
    public decimal TranslationCostUsd { get; set; }
    public decimal VoiceCostUsd { get; set; }
    public decimal VideoCostUsd { get; set; }
    public decimal RetryCostUsd { get; set; }
    public Dictionary<PipelineStage, decimal> CostByStage { get; set; } = new();
}
