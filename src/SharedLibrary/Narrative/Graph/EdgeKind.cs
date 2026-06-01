namespace SharedLibrary.Narrative.Graph;

/// <summary>
/// BNOS Layer 1 — kind of relationship between two narrative nodes.
/// Mirrors the <c>EdgeType</c> values used by the Conversation Runtime Engine
/// (Commit 5) so the same vocabulary spans narrative- and dialogue-level graphs.
/// </summary>
/// <remarks>
/// Source: "Cinematic OS Development.docx" §13.3 — Conversation Edges.
/// </remarks>
public enum EdgeKind
{
    /// <summary>Plain ordering: A finishes, then B starts.</summary>
    Sequential = 0,

    /// <summary>B starts before A is finished (B cuts A off).</summary>
    Interrupt = 1,

    /// <summary>A and B run with overlap — both active for some window.</summary>
    Overlap = 2,

    /// <summary>B is a reaction to A — dependent on A having fired but visually responsive.</summary>
    Reaction = 3,
}
