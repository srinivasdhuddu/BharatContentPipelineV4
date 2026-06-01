using System;

namespace SharedLibrary.Narrative.Mutation;

/// <summary>
/// BNOS Commit 8a — thrown when no mutator in the active strategy chain can
/// repair a graph, or when a mutator is invoked despite
/// <see cref="INarrativeMutator.CanApply"/> returning false.
///
/// <para>
/// Caught and surfaced as a "self-correction failed" diagnostic by the
/// orchestrator (Commit 8c) — at which point the job is parked for human
/// review rather than infinitely re-rendered.
/// </para>
/// </summary>
public sealed class MutationException : Exception
{
    /// <summary>
    /// Stable label of the validator whose rejection started the loop
    /// (mirrors <see cref="MutationContext.ValidatorLabel"/>).
    /// </summary>
    public string ValidatorLabel { get; }

    public MutationException(string validatorLabel, string message)
        : base(message)
    {
        ValidatorLabel = validatorLabel;
    }

    public MutationException(string validatorLabel, string message, Exception inner)
        : base(message, inner)
    {
        ValidatorLabel = validatorLabel;
    }
}
