using System.Collections.Generic;
using SharedLibrary.Narrative.Graph;

namespace SharedLibrary.Narrative.Mutation;

/// <summary>
/// BNOS Commit 8a — output of <see cref="INarrativeMutator.Apply"/>.
///
/// Bundles the new <see cref="NarrativeGraph"/> with a structured description
/// of what changed so an audit trail row can be written verbatim into
/// <c>intel.NarrativeMutations</c> once the loop is wired (Commit 8b/8c).
/// </summary>
/// <param name="MutatedGraph">
/// The new graph. Always a fresh, structurally-valid instance — the original
/// graph is never mutated in place.
/// </param>
/// <param name="MutatorLabel">
/// Stable label of the mutator that produced this result
/// (e.g. <c>"inject-conflict-node"</c>, <c>"adjust-duration"</c>).
/// </param>
/// <param name="Description">
/// Human-readable one-liner — included in audit trail and surfaced on the UI
/// Whisper rail.
/// </param>
/// <param name="AffectedNodeIds">
/// Ids of the nodes added, modified, or removed by this mutation. Sorted
/// ordinal-asc for deterministic output.
/// </param>
public sealed record MutationResult(
    NarrativeGraph MutatedGraph,
    string MutatorLabel,
    string Description,
    IReadOnlyList<string> AffectedNodeIds);
