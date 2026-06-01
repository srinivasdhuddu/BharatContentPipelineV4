using System;
using System.Collections.Generic;
using System.Linq;
using SharedLibrary.Narrative.Graph;

namespace SharedLibrary.Narrative.Mutation;

/// <summary>
/// BNOS Commit 8a — second-line repair for tension collapse and over-long
/// setup phases.
///
/// <para>
/// Shrinks the longest <see cref="NarrativePhase.Setup"/> /
/// <see cref="NarrativePhase.Hook"/> node by a configurable factor (default
/// 30%, floor 4 seconds). Targets the global root cause: too much exposition
/// dragging the tension curve flat. When the validator points at a specific
/// node, that node is shrunk instead.
/// </para>
/// </summary>
public sealed class AdjustDurationMutator : INarrativeMutator
{
    public const string LabelConst = "adjust-duration";
    public string Label => LabelConst;

    /// <summary>Multiplier applied to the target node's duration. Must be in (0, 1).</summary>
    public double ShrinkFactor { get; }

    /// <summary>Hard floor on the resulting duration. Must be &gt;= 1.</summary>
    public int MinDurationSeconds { get; }

    public AdjustDurationMutator(double shrinkFactor = 0.7, int minDurationSeconds = 4)
    {
        if (shrinkFactor is <= 0 or >= 1)
            throw new ArgumentOutOfRangeException(nameof(shrinkFactor), "Must be in the open interval (0, 1).");
        if (minDurationSeconds < 1)
            throw new ArgumentOutOfRangeException(nameof(minDurationSeconds), "Must be >= 1.");
        ShrinkFactor = shrinkFactor;
        MinDurationSeconds = minDurationSeconds;
    }

    public bool CanApply(NarrativeGraph graph, MutationContext context)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(context);
        return ResolveTarget(graph, context) is { } target && CanShrink(target);
    }

    public MutationResult Apply(NarrativeGraph graph, MutationContext context)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(context);

        var target = ResolveTarget(graph, context);
        if (target is null || !CanShrink(target))
            throw new MutationException(
                context.ValidatorLabel,
                $"{LabelConst}: no shrinkable target found (factor={ShrinkFactor}, floor={MinDurationSeconds}s).");

        var newDuration = Math.Max(MinDurationSeconds, (int)Math.Floor(target.DurationSeconds * ShrinkFactor));
        // CanShrink already guaranteed strict reduction, but defensively guard:
        if (newDuration >= target.DurationSeconds)
            newDuration = target.DurationSeconds - 1;

        var shrunk = target with { DurationSeconds = newDuration };
        var newNodes = graph.Nodes.Select(n => n.Id == target.Id ? shrunk : n).ToList();
        var mutated = new NarrativeGraph(newNodes, graph.Edges);

        return new MutationResult(
            MutatedGraph: mutated,
            MutatorLabel: Label,
            Description:
                $"Shrunk node '{target.Id}' ({target.Phase}) from {target.DurationSeconds}s → {newDuration}s " +
                $"to tighten the {context.ValidatorLabel} window.",
            AffectedNodeIds: new[] { target.Id });
    }

    private bool CanShrink(NarrativeNode node)
    {
        var proposed = (int)Math.Floor(node.DurationSeconds * ShrinkFactor);
        proposed = Math.Max(MinDurationSeconds, proposed);
        return proposed < node.DurationSeconds && node.DurationSeconds > MinDurationSeconds;
    }

    private static NarrativeNode? ResolveTarget(NarrativeGraph graph, MutationContext context)
    {
        if (!string.IsNullOrWhiteSpace(context.TargetNodeId) &&
            graph.NodeById.TryGetValue(context.TargetNodeId!, out var explicitNode))
            return explicitNode;

        // Otherwise: longest Setup or Hook node.
        return graph.Nodes
            .Where(n => n.Phase is NarrativePhase.Setup or NarrativePhase.Hook)
            .OrderByDescending(n => n.DurationSeconds)
            .ThenBy(n => n.Id, StringComparer.Ordinal)
            .FirstOrDefault();
    }
}
