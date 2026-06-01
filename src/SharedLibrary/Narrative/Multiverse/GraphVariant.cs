using SharedLibrary.Narrative.Graph;

namespace SharedLibrary.Narrative.Multiverse;

/// <summary>
/// BNOS Commit 17 — one candidate produced by <see cref="IGraphVariantGenerator"/>.
/// </summary>
/// <param name="Graph">The mutated graph. Pure value reference; immutable per <see cref="NarrativeGraph"/> contract.</param>
/// <param name="MutatorLabel">Stable label of the mutator that produced this variant (for audit).</param>
/// <param name="Description">Human-readable description for logs/lens.</param>
public sealed record GraphVariant(
    NarrativeGraph Graph,
    string MutatorLabel,
    string Description);
