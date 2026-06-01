using System;

namespace IntelligenceService.Data.Entities;

/// <summary>
/// BNOS Commit 15 — <c>intel.MemoryThreads</c> (BNOS06). One row per
/// authored memory thread (Setup→Payoff). Owned by IntelligenceService
/// per ADR-0010 — written exclusively through the HTTP surface.
/// </summary>
public class MemoryThreadEntity
{
    public Guid     Id { get; set; }
    public Guid     NarrativePlanId { get; set; }
    public Guid     JobId { get; set; }

    /// <summary>Stable thread identifier (the <c>memory.setup</c>/<c>memory.payoff</c> tag value).</summary>
    public string   Name { get; set; } = string.Empty;

    public string   SetupNodeId { get; set; } = string.Empty;
    public string?  PayoffNodeId { get; set; }
    public int      SetupTimeSeconds { get; set; }
    public int?     ExpectedPayoffWindowSeconds { get; set; }

    /// <summary>Open / Resolved / Abandoned (mirrors <c>SharedLibrary.Narrative.Memory.MemoryThreadStatus</c>).</summary>
    public int      Status { get; set; }

    public DateTime CreatedAt { get; set; }
}
