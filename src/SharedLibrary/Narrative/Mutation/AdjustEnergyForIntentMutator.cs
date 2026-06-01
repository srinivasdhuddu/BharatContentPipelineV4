using System;
using System.Collections.Generic;
using System.Linq;
using SharedLibrary.Narrative.Graph;
using SharedLibrary.Narrative.Script;

namespace SharedLibrary.Narrative.Mutation;

/// <summary>
/// BNOS Commit 13 — Intent Primitives Layer (closes critic-response gap G1).
///
/// <para>
/// Mutator paired with <c>IntentValidator</c>. When the validator raises
/// <see cref="ValidatorLabelMapper.LabelIntentStakesMismatch"/> this mutator boosts the
/// tension and conflict delta-overrides on a target node so the next VM run climbs
/// closer to the plan's locked <see cref="NarrativeIntent.StakesLevel"/> /
/// <see cref="NarrativeIntent.Urgency"/>.
/// </para>
/// <para>
/// <b>Locked behaviour</b>: the boost amounts are deterministic functions of the intent
/// scalars (no randomness, no clock).
/// </para>
/// <list type="bullet">
///   <item><c>tension boost = StakesLevel × <see cref="StakesBoostScale"/></c></item>
///   <item><c>conflict boost = Urgency × <see cref="UrgencyBoostScale"/></c></item>
/// </list>
/// <para>
/// Existing payload overrides on the target node are preserved when larger than the boost
/// (we never weaken a stronger signal).
/// </para>
/// </summary>
public sealed class AdjustEnergyForIntentMutator : INarrativeMutator
{
    public const string LabelConst = "adjust-energy-for-intent";
    public string Label => LabelConst;

    /// <summary>Multiplier applied to <see cref="NarrativeIntent.StakesLevel"/> for the tension boost.</summary>
    public const double StakesBoostScale = 0.20;

    /// <summary>Multiplier applied to <see cref="NarrativeIntent.Urgency"/> for the conflict boost.</summary>
    public const double UrgencyBoostScale = 0.20;

    private readonly NarrativeIntent? _intent;

    /// <summary>Default constructor — mutator is a no-op when no intent is wired in.</summary>
    public AdjustEnergyForIntentMutator() : this(intent: null) { }

    public AdjustEnergyForIntentMutator(NarrativeIntent? intent) => _intent = intent;

    public NarrativeIntent? Intent => _intent;

    public bool CanApply(NarrativeGraph graph, MutationContext context)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(context);
        if (_intent is null) return false;
        if (!string.Equals(context.ValidatorLabel, ValidatorLabelMapper.LabelIntentStakesMismatch, StringComparison.Ordinal))
            return false;
        return ResolveTarget(graph, context) is not null;
    }

    public MutationResult Apply(NarrativeGraph graph, MutationContext context)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(context);
        if (_intent is null)
            throw new MutationException(context.ValidatorLabel,
                $"{LabelConst}: cannot apply without a NarrativeIntent.");

        var target = ResolveTarget(graph, context)
            ?? throw new MutationException(context.ValidatorLabel,
                $"{LabelConst}: graph has no node available to receive an intent boost.");

        var stakesBoost   = _intent.StakesLevel * StakesBoostScale;
        var urgencyBoost  = _intent.Urgency     * UrgencyBoostScale;

        var newTension  = MaxNullable(target.Payload.TensionDeltaOverride,  stakesBoost);
        var newConflict = MaxNullable(target.Payload.ConflictDeltaOverride, urgencyBoost);

        var newPayload = target.Payload with
        {
            TensionDeltaOverride  = newTension,
            ConflictDeltaOverride = newConflict,
        };
        var rewritten = target with { Payload = newPayload };
        var newNodes = graph.Nodes.Select(n => n.Id == target.Id ? rewritten : n).ToList();
        var mutated = new NarrativeGraph(newNodes, graph.Edges);

        return new MutationResult(
            MutatedGraph: mutated,
            MutatorLabel: Label,
            Description:
                $"Boosted node '{target.Id}' tensionΔ→{newTension:F3}, conflictΔ→{newConflict:F3} " +
                $"to align with intent (stakes={_intent.StakesLevel:F2}, urgency={_intent.Urgency:F2}).",
            AffectedNodeIds: new[] { target.Id });
    }

    private static double MaxNullable(double? existing, double candidate) =>
        existing is { } ex && ex >= candidate ? ex : candidate;

    private static NarrativeNode? ResolveTarget(NarrativeGraph graph, MutationContext context)
    {
        if (!string.IsNullOrWhiteSpace(context.TargetNodeId) &&
            graph.NodeById.TryGetValue(context.TargetNodeId!, out var explicitNode))
            return explicitNode;

        // Otherwise: pick the longest-duration node (highest leverage for an energy boost).
        return graph.Nodes
            .OrderByDescending(n => n.DurationSeconds)
            .ThenBy(n => n.Id, StringComparer.Ordinal)
            .FirstOrDefault();
    }
}
