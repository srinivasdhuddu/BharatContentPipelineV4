using SharedLibrary.Narrative.Graph;

namespace SharedLibrary.Narrative.Perception;

/// <summary>
/// BNOS Phase I §2 — the renamed-NCE layer.
///
/// <para>
/// Walks a <see cref="NarrativeGraph"/> and produces a
/// <see cref="PerceptionTrace"/>: surprise, coherence, expectation
/// stability, and meaning density.
/// </para>
/// <para>
/// <b>Locks</b>: §I-2 (purity — no clock, no random, no IO),
/// §I-3 (read-only — never mutates the graph or generates content),
/// §2 (no ML, no physics, no rendering).
/// </para>
/// </summary>
public interface IPerceptionEngine
{
    /// <summary>Stable identifier (e.g. "perception-default-v1"). Logged in audits.</summary>
    string Name { get; }

    /// <summary>Observe a graph and return its perceptual trace.</summary>
    PerceptionTrace Observe(NarrativeGraph graph);
}
