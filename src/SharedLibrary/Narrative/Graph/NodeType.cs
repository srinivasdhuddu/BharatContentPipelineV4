namespace SharedLibrary.Narrative.Graph;

/// <summary>
/// BNOS Layer 1 — graph topology classification of a <see cref="NarrativeNode"/>.
/// Drives the <c>TopologicalNarrativeScheduler</c>'s parallel-slot &amp; sync-point logic.
/// Independent from the story-phase classification (<see cref="NarrativePhase"/>).
/// </summary>
/// <remarks>
/// Source: "Cinematic OS Development.docx" §5.1 — DAG node types.
/// </remarks>
public enum NodeType
{
    /// <summary>Normal sequential progression — one in, one out.</summary>
    Linear = 0,

    /// <summary>May execute concurrently with sibling Parallel nodes inside the same slot.</summary>
    Parallel = 1,

    /// <summary>Hard barrier — must wait for ALL predecessors to complete before starting.</summary>
    SyncPoint = 2,

    /// <summary>Branch chooser — successor is decided at runtime by a <see cref="NarrativeEdge.Rule"/>.</summary>
    Conditional = 3,

    /// <summary>Joins multiple branches into one continuation. Like SyncPoint but logical, not temporal.</summary>
    Merge = 4,
}
