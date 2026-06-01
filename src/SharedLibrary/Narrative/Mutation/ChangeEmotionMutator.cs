using System;
using System.Collections.Generic;
using System.Linq;
using SharedLibrary.Narrative.Graph;

namespace SharedLibrary.Narrative.Mutation;

/// <summary>
/// BNOS Commit 8a — flips the dominant emotion on a target node (and
/// optionally bumps its tension delta override) to repair a flat or
/// monotonic emotion curve.
///
/// <para>
/// When the validator points at a specific node, that node is rewritten.
/// Otherwise the mutator targets the most "calm-coded" node on the path
/// nearest the failure time.
/// </para>
/// </summary>
public sealed class ChangeEmotionMutator : INarrativeMutator
{
    public const string LabelConst = "change-emotion";
    public string Label => LabelConst;

    /// <summary>Default replacement emotion when the context offers no hint.</summary>
    public const string DefaultReplacementEmotion = "tension";

    /// <summary>
    /// Emotions considered "low energy" — eligible for replacement by default.
    /// Lower-cased for ordinal-insensitive match.
    /// </summary>
    private static readonly HashSet<string> CalmEmotions = new(StringComparer.OrdinalIgnoreCase)
    {
        "calm", "neutral", "peaceful", "relaxed", "exposition",
    };

    /// <summary>
    /// Tension delta override stamped onto the rewritten node's payload so
    /// the energy engine sees the lift even before downstream rules fire.
    /// </summary>
    public const double InjectedTensionDelta = 0.15;

    public string ReplacementEmotion { get; }

    public ChangeEmotionMutator(string replacementEmotion = DefaultReplacementEmotion)
    {
        if (string.IsNullOrWhiteSpace(replacementEmotion))
            throw new ArgumentException("Replacement emotion must be non-empty.", nameof(replacementEmotion));
        ReplacementEmotion = replacementEmotion;
    }

    public bool CanApply(NarrativeGraph graph, MutationContext context)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(context);
        return ResolveTarget(graph, context) is not null;
    }

    public MutationResult Apply(NarrativeGraph graph, MutationContext context)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(context);

        var target = ResolveTarget(graph, context)
            ?? throw new MutationException(
                context.ValidatorLabel,
                $"{LabelConst}: no node carries a calm-coded emotion suitable for rewrite.");

        var oldEmotion = target.Emotion;
        var newPayload = target.Payload with
        {
            TensionDeltaOverride = InjectedTensionDelta,
        };
        var rewritten = target with
        {
            Emotion = ReplacementEmotion,
            Payload = newPayload,
        };
        var newNodes = graph.Nodes.Select(n => n.Id == target.Id ? rewritten : n).ToList();
        var mutated = new NarrativeGraph(newNodes, graph.Edges);

        return new MutationResult(
            MutatedGraph: mutated,
            MutatorLabel: Label,
            Description:
                $"Rewrote node '{target.Id}' emotion '{oldEmotion}' → '{ReplacementEmotion}' " +
                $"with tension Δ+{InjectedTensionDelta:F2} to repair {context.ValidatorLabel}.",
            AffectedNodeIds: new[] { target.Id });
    }

    private static NarrativeNode? ResolveTarget(NarrativeGraph graph, MutationContext context)
    {
        if (!string.IsNullOrWhiteSpace(context.TargetNodeId) &&
            graph.NodeById.TryGetValue(context.TargetNodeId!, out var explicitNode))
            return explicitNode;

        // Otherwise: first calm-coded node in deterministic order.
        return graph.Nodes
            .Where(n => CalmEmotions.Contains(n.Emotion))
            .OrderBy(n => n.Id, StringComparer.Ordinal)
            .FirstOrDefault();
    }
}
