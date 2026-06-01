namespace SharedLibrary.Narrative.Mutation;

/// <summary>
/// BNOS Commit 8a — Self-Correction Loop.
///
/// Trigger context handed to every <see cref="INarrativeMutator"/> when a
/// validator (e.g. <c>TensionCollapseValidator</c>) rejects a graph. Carries
/// just enough information to make a deterministic, locally-scoped mutation
/// — no DI, no DB, no clock.
/// </summary>
/// <param name="ValidatorLabel">
/// Stable label of the validator that rejected the graph
/// (e.g. <c>"tension-collapse"</c>, <c>"flat-conflict"</c>). Mutators dispatch
/// on this label.
/// </param>
/// <param name="CurrentTimeSeconds">
/// Wall-clock second at which the validator threw, projected onto the graph's
/// scheduled timeline. <c>0</c> when not localised in time.
/// </param>
/// <param name="TargetNodeId">
/// Optional id of the node the validator points at as the proximate cause.
/// May be <c>null</c> — strategies must still be able to act on graph-wide
/// signals.
/// </param>
/// <param name="DiagnosticMessage">
/// Optional human-readable diagnostic from the validator (preserved for
/// audit-trail rows in <c>intel.NarrativeMutations</c>).
/// </param>
public sealed record MutationContext(
    string ValidatorLabel,
    int CurrentTimeSeconds = 0,
    string? TargetNodeId = null,
    string? DiagnosticMessage = null);
