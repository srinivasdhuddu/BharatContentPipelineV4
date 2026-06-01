using SharedLibrary.Narrative.Graph;

namespace SharedLibrary.Narrative.Mutation;

/// <summary>
/// BNOS Commit 8a — picks the right <see cref="INarrativeMutator"/> for a
/// rejected graph and runs it. The orchestrator (Commit 8c) will wrap this
/// strategy with persistence + retry budget, but the strategy itself stays
/// pure.
/// </summary>
public interface INarrativeMutationStrategy
{
    /// <summary>
    /// Walk the configured mutator chain and apply the first one whose
    /// <see cref="INarrativeMutator.CanApply"/> returns true. Throws
    /// <see cref="MutationException"/> if every mutator declines.
    /// </summary>
    MutationResult Repair(NarrativeGraph graph, MutationContext context);
}
