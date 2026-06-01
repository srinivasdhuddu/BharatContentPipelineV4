using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Narrative.Graph;

/// <summary>
/// BNOS Layer 1 — a single node of the Executable Narrative Graph (ENG).
///
/// Every node is a state-transformation step the Narrative VM applies to
/// <c>NarrativeState</c>. The combination of <see cref="Type"/> (graph topology)
/// and <see cref="Phase"/> (story phase) drives both scheduling and energy updates.
/// </summary>
/// <param name="Id">Stable, human-readable id (e.g. "scene_3_storm"). Must be unique within a graph.</param>
/// <param name="Type">Graph topology — drives the scheduler.</param>
/// <param name="Phase">Story phase — drives the energy engine.</param>
/// <param name="DurationSeconds">Wall-clock duration this node consumes when executed. Must be &gt; 0.</param>
/// <param name="Emotion">Dominant emotion label (free text e.g. "fear", "calm", "desperation"). Lower-cased by convention.</param>
/// <param name="Characters">Stable ids of characters whose state is updated by this node.</param>
/// <param name="Payload">Optional per-node overrides &amp; tags.</param>
public sealed record NarrativeNode(
    string Id,
    NodeType Type,
    NarrativePhase Phase,
    int DurationSeconds,
    string Emotion,
    IReadOnlyList<string> Characters,
    NodePayload Payload)
{
    /// <summary>
    /// Convenience factory for the most common case: a sequential, single-character beat.
    /// </summary>
    public static NarrativeNode Sequential(
        string id,
        NarrativePhase phase,
        int durationSeconds,
        string emotion,
        params string[] characters) =>
        new(id, NodeType.Linear, phase, durationSeconds, emotion,
            characters.ToList().AsReadOnly(),
            NodePayload.Empty);
}
