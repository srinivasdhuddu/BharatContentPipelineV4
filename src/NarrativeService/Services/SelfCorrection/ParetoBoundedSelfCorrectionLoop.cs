using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using SharedLibrary.Narrative.Mutation;
using SharedLibrary.Narrative.Multiverse;

namespace NarrativeService.Services.SelfCorrection;

/// <summary>
/// BNOS Commit 17 — Pareto-Bounded Graph Multiverse-Lite (closes critic-response gap G5).
///
/// <para>
/// Alternative <see cref="ISelfCorrectionLoop"/> implementation. Generates
/// 1–N cheap graph-level variants (no rendering) via
/// <see cref="IGraphVariantGenerator"/>, scores each via
/// <see cref="IMultiObjectiveScorer"/>, drops dominated variants via
/// <see cref="ParetoSelector"/>, then persists the winner's audit row
/// through the same single-writer surface as <see cref="DefaultSelfCorrectionLoop"/>.
/// </para>
/// <para>
/// Behind a feature flag — <see cref="DefaultSelfCorrectionLoop"/> remains the
/// default until the Pareto variant proves out on real plans.
/// </para>
/// </summary>
public sealed class ParetoBoundedSelfCorrectionLoop : ISelfCorrectionLoop
{
    private readonly IGraphVariantGenerator _generator;
    private readonly IMultiObjectiveScorer _scorer;
    private readonly INarrativeMutationWriter _writer;
    private readonly MultiObjectiveWeights _weights;
    private readonly int _maxVariants;

    public ParetoBoundedSelfCorrectionLoop(
        IGraphVariantGenerator generator,
        IMultiObjectiveScorer scorer,
        INarrativeMutationWriter writer,
        MultiObjectiveWeights? weights = null,
        int maxVariants = DefaultGraphVariantGenerator.DefaultMaxVariants)
    {
        _generator   = generator ?? throw new ArgumentNullException(nameof(generator));
        _scorer      = scorer    ?? throw new ArgumentNullException(nameof(scorer));
        _writer      = writer    ?? throw new ArgumentNullException(nameof(writer));
        _weights     = weights   ?? MultiObjectiveWeights.Default;
        if (maxVariants <= 0)
            throw new ArgumentOutOfRangeException(nameof(maxVariants), maxVariants, "maxVariants must be positive.");
        _maxVariants = maxVariants;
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
        var variants = _generator.Generate(request.CurrentGraph, ctx, _maxVariants);
        if (variants.Count == 0)
        {
            throw new MutationException(
                ctx.ValidatorLabel,
                $"ParetoBoundedSelfCorrectionLoop: generator produced 0 variants for validator '{ctx.ValidatorLabel}'.");
        }

        var scored = new List<(GraphVariant Variant, MultiObjectiveScore Score)>(variants.Count);
        foreach (var v in variants)
            scored.Add((v, _scorer.Score(v.Graph)));

        var selection = ParetoSelector.Select(scored, _weights)!;

        // BNOS Post-G5 — emit telemetry **before** persisting, so a writer
        // failure cannot skew the rolling counts.
        MultiverseTelemetry.Record(
            variantsGenerated: variants.Count,
            frontierSize: selection.Frontier.Count,
            winnerMutatorLabel: selection.Variant.MutatorLabel,
            winnerWeightedScore: selection.WeightedScore);

        var audit = new NarrativeMutationAudit(
            NarrativePlanId: request.NarrativePlanId,
            TriggeringValidatorLabel: ctx.ValidatorLabel,
            Strategy: selection.Variant.MutatorLabel,
            IterationNumber: request.IterationNumber,
            DiagnosticMessage: FrontierAuditPayload.Encode(
                scored,
                selection,
                request.DiagnosticMessage ?? selection.Variant.Description));

        var auditId = await _writer.AppendAsync(audit, ct).ConfigureAwait(false);

        return new SelfCorrectionOutcome(
            MutationApplied: true,
            AppliedValidatorLabel: ctx.ValidatorLabel,
            AppliedStrategy: selection.Variant.MutatorLabel,
            MutatedGraph: selection.Variant.Graph,
            AuditEntryId: auditId,
            Description:
                $"pareto:{selection.Variant.MutatorLabel} " +
                $"weighted={selection.WeightedScore:F3} " +
                $"frontier={selection.Frontier.Count}/{variants.Count} :: {selection.Variant.Description}");
    }
}
