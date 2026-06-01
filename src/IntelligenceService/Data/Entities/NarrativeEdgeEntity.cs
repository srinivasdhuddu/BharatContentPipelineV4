using System;

namespace IntelligenceService.Data.Entities;

/// <summary>BNOS — <c>intel.NarrativeEdges</c>. One row per ENG edge within a plan.</summary>
public class NarrativeEdgeEntity
{
    public Guid Id { get; set; }
    public Guid NarrativePlanId { get; set; }

    public string FromNodeKey { get; set; } = string.Empty;
    public string ToNodeKey { get; set; } = string.Empty;

    public int EdgeKind { get; set; }
    public int Dependency { get; set; }
    public string? Rule { get; set; }

    public DateTime CreatedAt { get; set; }
}
