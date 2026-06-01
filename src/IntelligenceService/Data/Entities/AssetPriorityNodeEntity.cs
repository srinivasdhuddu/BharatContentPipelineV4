using System;

namespace IntelligenceService.Data.Entities;

/// <summary>
/// BNOS — <c>intel.AssetPriorityNodes</c>. Per-asset priority entry used by the
/// AssetReadinessScheduler to decide pre-warm order. One row per asset per plan.
/// </summary>
public class AssetPriorityNodeEntity
{
    public Guid Id { get; set; }
    public Guid NarrativePlanId { get; set; }
    public string AssetKey { get; set; } = string.Empty;
    public double PriorityScore { get; set; }
    public int Tier { get; set; } // 0 = critical-path, 1 = main, 2 = nice-to-have
    public DateTime CreatedAt { get; set; }
}
