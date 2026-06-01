using SharedLibrary.Narrative.Graph;

namespace SharedLibrary.Narrative.Mutation;

/// <summary>
/// BNOS Commit 8a — Self-Correction Loop.
///
/// <para>
/// A pure, deterministic transformation from a <see cref="NarrativeGraph"/>
/// (rejected by some validator) and a <see cref="MutationContext"/>
/// (carrying the rejection details) to a new, structurally-valid
/// <see cref="NarrativeGraph"/>.
/// </para>
/// <para>
/// Implementations are <b>pure</b>: no DI, no DB, no clock, no async.
/// Same <c>(graph, context)</c> in ⇒ byte-identical <see cref="MutationResult"/>
/// out. The orchestration / persistence layers wrap mutators (Commit 8b/8c).
/// </para>
/// </summary>
public interface INarrativeMutator
{
    /// <summary>
    /// Stable label that identifies this mutator family. Used as the
    /// <see cref="MutationResult.MutatorLabel"/> and as the dispatch key
    /// inside <see cref="DefaultMutationStrategy"/>.
    /// </summary>
    string Label { get; }

    /// <summary>
    /// True iff this mutator can do something useful with the supplied
    /// <paramref name="graph"/> + <paramref name="context"/>. Must be
    /// side-effect free.
    /// </summary>
    bool CanApply(NarrativeGraph graph, MutationContext context);

    /// <summary>
    /// Produce a new graph + audit row. Throws
    /// <see cref="MutationException"/> if invoked when <see cref="CanApply"/>
    /// would return false, or if the resulting graph would violate
    /// <c>NarrativeGraph</c> invariants (no cycles, all edge endpoints exist,
    /// all nodes have positive duration).
    /// </summary>
    MutationResult Apply(NarrativeGraph graph, MutationContext context);
}
