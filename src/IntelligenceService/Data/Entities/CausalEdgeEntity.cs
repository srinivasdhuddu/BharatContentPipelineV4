using System;

namespace IntelligenceService.Data.Entities;

/// <summary>
/// BNOS Commit 16b — <c>intel.CausalEdges</c> (BNOS07). One row per applied
/// (source, rule, target) edge produced by the
/// <c>SharedLibrary.Narrative.Causal.CausalPropagator</c>. Owned by
/// IntelligenceService per ADR-0010 — written exclusively through the
/// HTTP surface.
/// </summary>
public class CausalEdgeEntity
{
    public Guid     Id { get; set; }
    public Guid     NarrativePlanId { get; set; }
    public Guid     JobId { get; set; }

    /// <summary>Optional id of the beat that produced the edge.</summary>
    public string?  NodeId { get; set; }

    public string   SourceEntityId { get; set; } = string.Empty;
    public string   RuleName       { get; set; } = string.Empty;
    public string   TargetEntityId { get; set; } = string.Empty;

    public double   EnergyDelta     { get; set; }
    public double   StabilityDelta  { get; set; }
    public double   AggressionDelta { get; set; }
    public double   ReactivityDelta { get; set; }

    /// <summary>Hop depth in the propagation BFS (0 = direct from source).</summary>
    public int      Depth { get; set; }

    public DateTime CreatedAt { get; set; }
}
