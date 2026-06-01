using System;

namespace IntelligenceService.Data.Entities;

/// <summary>
/// BNOS — <c>intel.AssetReadinessSchedules</c>. When each asset is expected to
/// be ready (relative to plan start). Drives JIT prewarm in OrchestratorService.
/// </summary>
public class AssetReadinessScheduleEntity
{
    public Guid Id { get; set; }
    public Guid NarrativePlanId { get; set; }
    public string AssetKey { get; set; } = string.Empty;
    public int ReadyAtSeconds { get; set; }
    public bool IsReady { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}
