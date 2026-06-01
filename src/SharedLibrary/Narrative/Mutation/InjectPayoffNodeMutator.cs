using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using SharedLibrary.Narrative.Graph;
using SharedLibrary.Narrative.Memory;

namespace SharedLibrary.Narrative.Mutation;

/// <summary>
/// BNOS Commit 15 — mutator paired with <see cref="Vm.MemoryClosureValidator"/>
/// and <see cref="Vm.DanglingForeshadowValidator"/>. When either fires, this
/// mutator injects a fresh Resolution-phase node tagged
/// <c>memory.payoff=&lt;thread&gt;</c> just before the first existing Resolution
/// node (or at the end of the graph). Resolves the FIRST open thread in
/// topological order — deterministic; the next mutation cycle handles the next.
/// </summary>
public sealed class InjectPayoffNodeMutator : INarrativeMutator
{
    public const string LabelConst = "inject-payoff-node";
    public string Label => LabelConst;

    public const int    InjectedDurationSeconds = 45;
    public const string InjectedEmotion         = "relief";

    public bool CanApply(NarrativeGraph graph, MutationContext context)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(context);
        if (!IsMemoryLabel(context.ValidatorLabel)) return false;
        return ResolveFirstOpenThread(graph) is not null;
    }

    public MutationResult Apply(NarrativeGraph graph, MutationContext context)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(context);
        if (!CanApply(graph, context))
            throw new MutationException(context.ValidatorLabel,
                $"{LabelConst}: nothing to repair — no open memory thread.");

        var (thread, setupNode) = ResolveFirstOpenThread(graph)!.Value;
        var anchor = graph.Nodes.FirstOrDefault(n => n.Phase == NarrativePhase.Resolution);
        var injectedId = NewInjectedId(graph);
        var tags = ImmutableDictionary<string, string>.Empty.Add(MemoryThreadKeys.Payoff, thread.Name);
        var injected = new NarrativeNode(
            Id: injectedId, Type: NodeType.Linear, Phase: NarrativePhase.Resolution,
            DurationSeconds: InjectedDurationSeconds, Emotion: InjectedEmotion,
            Characters: setupNode.Characters.ToList().AsReadOnly(),
            Payload: new NodePayload(Tags: tags));

        var newNodes = graph.Nodes.Append(injected).ToList();
        var rerouted = new List<NarrativeEdge>(graph.Edges.Count + 1);
        if (anchor is not null)
        {
            foreach (var e in graph.Edges)
            {
                rerouted.Add(
                    e.ToNodeId == anchor.Id && e.Kind == EdgeKind.Sequential && e.Dependency == DependencyKind.Hard
                        ? e with { ToNodeId = injectedId }
                        : e);
            }
            rerouted.Add(new NarrativeEdge(injectedId, anchor.Id, EdgeKind.Sequential, DependencyKind.Hard, "self-correct/inject-payoff"));
        }
        else
        {
            rerouted.AddRange(graph.Edges);
            var tail = graph.Nodes[^1];
            rerouted.Add(new NarrativeEdge(tail.Id, injectedId, EdgeKind.Sequential, DependencyKind.Hard, "self-correct/inject-payoff"));
        }

        return new MutationResult(
            MutatedGraph: new NarrativeGraph(newNodes, rerouted),
            MutatorLabel: Label,
            Description: $"Injected payoff node '{injectedId}' for thread '{thread.Name}' (setup '{setupNode.Id}').",
            AffectedNodeIds: anchor is null ? new[] { injectedId } : new[] { injectedId, anchor.Id });
    }

    private static bool IsMemoryLabel(string label) =>
        string.Equals(label, ValidatorLabelMapper.LabelUnresolvedThread,    StringComparison.OrdinalIgnoreCase) ||
        string.Equals(label, ValidatorLabelMapper.LabelDanglingForeshadow,  StringComparison.OrdinalIgnoreCase);

    private static (MemoryThread thread, NarrativeNode setupNode)? ResolveFirstOpenThread(NarrativeGraph graph)
    {
        foreach (var t in MemoryGraphAnalyzer.Derive(graph))
        {
            if (t.Status != MemoryThreadStatus.Open) continue;
            if (graph.NodeById.TryGetValue(t.SetupNodeId, out var setup))
                return (t, setup);
        }
        return null;
    }

    private static string NewInjectedId(NarrativeGraph graph)
    {
        var i = 0;
        while (graph.NodeById.ContainsKey($"injected_payoff_{i}")) i++;
        return $"injected_payoff_{i}";
    }
}
