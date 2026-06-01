using System;

namespace IntelligenceService.Data.Entities;

/// <summary>
/// BNOS Commit 13 — <c>intel.IntentConstraints</c> (BNOS04).
///
/// <para>
/// Plan-level locked intent (Theme / CoreConflict / StakesLevel / Urgency /
/// EmotionalWeight) authored upstream and persisted here for read-back by the
/// VM and downstream services. Owned exclusively by IntelligenceService per
/// ADR-0010 — written via the IntelligenceService HTTP surface, never directly.
/// </para>
/// </summary>
public class IntentConstraintsEntity
{
    public Guid Id { get; set; }

    /// <summary>The plan this intent belongs to.</summary>
    public Guid NarrativePlanId { get; set; }

    /// <summary>One-line theme statement.</summary>
    public string Theme { get; set; } = string.Empty;

    /// <summary>One-line conflict statement.</summary>
    public string CoreConflict { get; set; } = string.Empty;

    /// <summary>Locked stakes magnitude in [0, 1].</summary>
    public double StakesLevel { get; set; }

    /// <summary>Locked urgency in [0, 1].</summary>
    public double Urgency { get; set; }

    /// <summary>Locked emotional weight in [0, 1].</summary>
    public double EmotionalWeight { get; set; }

    public DateTime CreatedAt { get; set; }
}
