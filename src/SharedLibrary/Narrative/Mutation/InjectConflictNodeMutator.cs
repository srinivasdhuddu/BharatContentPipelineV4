using System;
using System.Collections.Generic;
using System.Linq;
using SharedLibrary.Narrative.Graph;

namespace SharedLibrary.Narrative.Mutation;

/// <summary>
/// BNOS Commit 8a — the canonical fix for the "mid-story tension collapse"
/// failure mode (Cinematic OS Development.docx §6).
///
/// <para>
/// Inserts a fresh <see cref="NarrativePhase.Conflict"/> node immediately
/// before the validator's target (or, if no target was supplied, before the
/// first <see cref="NarrativePhase.Resolution"/> node). The injected node
/// inherits the predecessor's character cast and is wired with a
/// <see cref="DependencyKind.Hard"/> sequential edge so the scheduler can
/// never sidestep it.
/// </para>
/// </summary>
public sealed class InjectConflictNodeMutator : INarrativeMutator
{
    public const string LabelConst = "inject-conflict-node";
    public string Label => LabelConst;

    /// <summary>Default duration assigned to the injected conflict beat.</summary>
    public const int InjectedDurationSeconds = 60;

    /// <summary>Default emotion label assigned to the injected conflict beat.</summary>
    public const string InjectedEmotion = "conflict";

    public bool CanApply(NarrativeGraph graph, MutationContext context)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(context);

        if (!IsTensionCollapseLabel(context.ValidatorLabel)) return false;
        return ResolveAnchor(graph, context) is not null;
    }

    public MutationResult Apply(NarrativeGraph graph, MutationContext context)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(context);

        if (!CanApply(graph, context))
            throw new MutationException(
                context.ValidatorLabel,
                $"{LabelConst}: nothing to inject — graph has no eligible anchor.");

        var anchor = ResolveAnchor(graph, context)!;
        var injectedId = NewInjectedId(graph);

        // Inherit characters from the anchor node so the new conflict beat is
        // populated by the same cast (otherwise the scheduler may strand it).
        var injected = new NarrativeNode(
            Id: injectedId,
            Type: NodeType.Linear,
            Phase: NarrativePhase.Conflict,
            DurationSeconds: InjectedDurationSeconds,
            Emotion: InjectedEmotion,
            Characters: anchor.Characters.ToList().AsReadOnly(),
            Payload: NodePayload.Empty);

        // Rewire: every Hard-Sequential edge currently pointing AT the anchor
        // gets re-targeted to the injected node, then we add a fresh
        // Hard-Sequential edge from injected → anchor. This preserves all
        // pre-anchor causality.
        var newNodes = graph.Nodes.Append(injected).ToList();
        var rerouted = new List<NarrativeEdge>(graph.Edges.Count + 1);
        foreach (var e in graph.Edges)
        {
            if (e.ToNodeId == anchor.Id &&
                e.Kind == EdgeKind.Sequential &&
                e.Dependency == DependencyKind.Hard)
            {
                rerouted.Add(e with { ToNodeId = injectedId });
            }
            else
            {
                rerouted.Add(e);
            }
        }
        rerouted.Add(new NarrativeEdge(
            FromNodeId: injectedId,
            ToNodeId: anchor.Id,
            Kind: EdgeKind.Sequential,
            Dependency: DependencyKind.Hard,
            Rule: "self-correct/inject-conflict"));

        var mutated = new NarrativeGraph(newNodes, rerouted);

        return new MutationResult(
            MutatedGraph: mutated,
            MutatorLabel: Label,
            Description: $"Injected conflict node '{injectedId}' before '{anchor.Id}' to repair tension collapse at {context.CurrentTimeSeconds}s.",
            AffectedNodeIds: new[] { injectedId, anchor.Id });
    }

    private static bool IsTensionCollapseLabel(string label) =>
        string.Equals(label, "tension-collapse", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(label, "flat-conflict", StringComparison.OrdinalIgnoreCase);

    private static NarrativeNode? ResolveAnchor(NarrativeGraph graph, MutationContext context)
    {
        // Explicit target wins.
        if (!string.IsNullOrWhiteSpace(context.TargetNodeId) &&
            graph.NodeById.TryGetValue(context.TargetNodeId!, out var explicitNode))
            return explicitNode;

        // Otherwise: anchor on the first Resolution node (deterministic ordinal).
        // If the graph has no Resolution, fall back to the first node whose phase
        // is Conflict or later — i.e. the place where the missing tension hurts.
        return graph.Nodes
            .FirstOrDefault(n => n.Phase == NarrativePhase.Resolution)
            ?? graph.Nodes.FirstOrDefault(n => n.Phase >= NarrativePhase.Conflict);
    }

    private static string NewInjectedId(NarrativeGraph graph)
    {
        // Deterministic id: count existing "inject_*" nodes and append the next ordinal.
        var existing = graph.Nodes.Count(n => n.Id.StartsWith("inject_", StringComparison.Ordinal));
        return $"inject_{existing + 1:D3}";
    }
}
