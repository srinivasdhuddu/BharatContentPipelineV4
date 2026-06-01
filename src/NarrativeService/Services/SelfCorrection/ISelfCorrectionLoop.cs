using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using SharedLibrary.Narrative.Graph;
using SharedLibrary.Narrative.Mutation;

namespace NarrativeService.Services.SelfCorrection;

/// <summary>BNOS Commit 8c — input to the self-correction loop.</summary>
public sealed record SelfCorrectionRequest(
    Guid NarrativePlanId,
    NarrativeGraph CurrentGraph,
    IReadOnlyList<string> FailedScorerNames,
    int IterationNumber,
    int CurrentTimeSeconds = 0,
    string? TargetNodeId = null,
    string? DiagnosticMessage = null);

/// <summary>BNOS Commit 8c — outcome of one self-correction pass.</summary>
public sealed record SelfCorrectionOutcome(
    bool MutationApplied,
    string? AppliedValidatorLabel,
    string? AppliedStrategy,
    NarrativeGraph? MutatedGraph,
    Guid? AuditEntryId,
    string Description);

/// <summary>
/// BNOS Commit 8c — the closing piece of the self-correction loop.
///
/// <para>
/// Given a current graph and the set of objective scorers that fell below their
/// locked thresholds (Commit 8b), this service:
/// </para>
/// <list type="number">
///   <item><description>Reduces the failed-scorer set to a single canonical validator label
///   (Commit 8c, <see cref="ValidatorLabelMapper"/>).</description></item>
///   <item><description>Asks the locked mutation chain (Commit 8a,
///   <see cref="INarrativeMutationStrategy"/>) to repair the graph.</description></item>
///   <item><description>Persists a <see cref="NarrativeMutationAudit"/> row through
///   IntelligenceService (Commit 8c, <see cref="INarrativeMutationWriter"/>).</description></item>
/// </list>
/// <para>
/// When no scorer failed, the loop is a no-op and returns
/// <see cref="SelfCorrectionOutcome.MutationApplied"/> = <c>false</c>.
/// </para>
/// </summary>
public interface ISelfCorrectionLoop
{
    Task<SelfCorrectionOutcome> CorrectAsync(SelfCorrectionRequest request, CancellationToken ct = default);
}
