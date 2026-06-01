namespace SharedLibrary.Narrative.Graph;

/// <summary>
/// BNOS Layer 1 — a directed edge in the ENG.
/// </summary>
/// <param name="FromNodeId">Predecessor node id.</param>
/// <param name="ToNodeId">Successor node id.</param>
/// <param name="Kind">Relationship kind — Sequential, Interrupt, Overlap, Reaction.</param>
/// <param name="Dependency">How strictly the scheduler must honour this edge.</param>
/// <param name="Rule">Optional human-readable rule label (e.g. "escalation", "release").</param>
public sealed record NarrativeEdge(
    string FromNodeId,
    string ToNodeId,
    EdgeKind Kind = EdgeKind.Sequential,
    DependencyKind Dependency = DependencyKind.Hard,
    string? Rule = null);
