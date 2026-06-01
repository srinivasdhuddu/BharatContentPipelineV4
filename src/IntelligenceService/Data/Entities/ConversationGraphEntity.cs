using System;

namespace IntelligenceService.Data.Entities;

/// <summary>
/// BNOS — <c>intel.ConversationGraphs</c>. Aggregate row representing one
/// <c>ConversationGraph</c> (turns + edges) for a Beat. Turns and edges are
/// stored as JSON because they are always read together and never queried
/// individually (matches NarrativeNodes.PayloadJson pattern).
/// </summary>
public class ConversationGraphEntity
{
    public Guid Id { get; set; }
    public Guid NarrativePlanId { get; set; }
    public Guid BeatId { get; set; }
    public string GraphKey { get; set; } = string.Empty;

    /// <summary>Serialised <c>IReadOnlyList&lt;DialogueTurn&gt;</c>.</summary>
    public string TurnsJson { get; set; } = "[]";

    /// <summary>Serialised <c>IReadOnlyList&lt;ConversationEdge&gt;</c>.</summary>
    public string EdgesJson { get; set; } = "[]";

    public DateTime CreatedAt { get; set; }
}
