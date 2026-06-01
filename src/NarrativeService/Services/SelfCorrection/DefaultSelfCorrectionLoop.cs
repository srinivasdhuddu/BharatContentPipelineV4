using System;
using System.Threading;
using System.Threading.Tasks;
using SharedLibrary.Narrative.Mutation;

namespace NarrativeService.Services.SelfCorrection;

/// <summary>
/// BNOS Commit 8c — default <see cref="ISelfCorrectionLoop"/> wiring.
/// </summary>
/// <remarks>
/// <para>Pure orchestration: maps failed scorers to a validator label, runs the
/// mutation chain, persists the audit row. The loop itself adds no policy
/// beyond what's already locked in §C — it just stitches Commits 8a and 8b
/// together so NarrativeService can act on a <c>ValidationReport</c>.</para>
/// <para>
/// When <see cref="DefaultMutationStrategy"/> declines the whole chain it
/// raises a <see cref="MutationException"/>; the loop bubbles this up so the
/// orchestrator (Commit 9) can park the job for human review rather than
/// silently dropping the failure on the floor.
/// </para>
/// </remarks>
public sealed class DefaultSelfCorrectionLoop : ISelfCorrectionLoop
{
    private readonly INarrativeMutationStrategy _strategy;
    private readonly INarrativeMutationWriter _writer;

    public DefaultSelfCorrectionLoop(INarrativeMutationStrategy strategy, INarrativeMutationWriter writer)
    {
        _strategy = strategy ?? throw new ArgumentNullException(nameof(strategy));
        _writer = writer ?? throw new ArgumentNullException(nameof(writer));
    }

    public async Task<SelfCorrectionOutcome> CorrectAsync(SelfCorrectionRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.CurrentGraph is null)
            throw new ArgumentException("CurrentGraph is required.", nameof(request));
        if (request.NarrativePlanId == Guid.Empty)
            throw new ArgumentException("NarrativePlanId is required.", nameof(request));
        if (request.IterationNumber < 0)
            throw new ArgumentOutOfRangeException(nameof(request), request.IterationNumber,
                "IterationNumber must be non-negative.");

        var ctx = ValidatorLabelMapper.BuildContext(
            request.FailedScorerNames,
            currentTimeSeconds: request.CurrentTimeSeconds,
            targetNodeId: request.TargetNodeId,
            diagnosticMessage: request.DiagnosticMessage);

        if (ctx is null)
        {
            return new SelfCorrectionOutcome(
                MutationApplied: false,
                AppliedValidatorLabel: null,
                AppliedStrategy: null,
                MutatedGraph: null,
                AuditEntryId: null,
                Description: "All thresholds met; no mutation required.");
        }

        ct.ThrowIfCancellationRequested();
        var result = _strategy.Repair(request.CurrentGraph, ctx);

        var audit = new NarrativeMutationAudit(
            NarrativePlanId: request.NarrativePlanId,
            TriggeringValidatorLabel: ctx.ValidatorLabel,
            Strategy: result.MutatorLabel,
            IterationNumber: request.IterationNumber,
            DiagnosticMessage: request.DiagnosticMessage ?? result.Description);

        var auditId = await _writer.AppendAsync(audit, ct).ConfigureAwait(false);

        return new SelfCorrectionOutcome(
            MutationApplied: true,
            AppliedValidatorLabel: ctx.ValidatorLabel,
            AppliedStrategy: result.MutatorLabel,
            MutatedGraph: result.MutatedGraph,
            AuditEntryId: auditId,
            Description: result.Description);
    }
}
