namespace SharedLibrary.Narrative.Graph;

/// <summary>
/// BNOS Layer 1 — dependency strength.
/// Tells the scheduler how strictly to honour an incoming edge.
/// </summary>
/// <remarks>
/// Source: "Cinematic OS Development.docx" §5.2 — Dependency model.
/// </remarks>
public enum DependencyKind
{
    /// <summary>Must complete before. Scheduler will wait.</summary>
    Hard = 0,

    /// <summary>Preferred ordering. Scheduler tries; can reorder under pressure.</summary>
    Soft = 1,

    /// <summary>Must align in time (matching start AND end).</summary>
    Sync = 2,
}
