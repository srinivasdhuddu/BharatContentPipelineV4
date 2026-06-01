using System;
using System.Collections.Generic;
using System.Linq;
using SharedLibrary.Narrative.Graph;

namespace SharedLibrary.Narrative.Mutation;

/// <summary>
/// BNOS Commit 8a — last-resort topology repair.
///
/// <para>
/// Replaces the first <see cref="DependencyKind.Soft"/> edge that points at a
/// calm/setup node with one that bypasses it, so the scheduler routes
/// around the dead-weight beat. Hard edges are never touched (they encode
/// causality). Self-loops and graph-invalidating reroutes are rejected up
/// front by <see cref="CanApply"/>.
/// </para>
/// </summary>
public sealed class RerouteEdgeMutator : INarrativeMutator
{
    public const string LabelConst = "reroute-edge";
    public string Label => LabelConst;

    public bool CanApply(NarrativeGraph graph, MutationContext context)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(context);
        return ResolveCandidate(graph) is not null;
    }

    public MutationResult Apply(NarrativeGraph graph, MutationContext context)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(context);

        var candidate = ResolveCandidate(graph)
            ?? throw new MutationException(
                context.ValidatorLabel,
                $"{LabelConst}: no soft edge into a calm bypass-able node was found.");

        var (edge, bypassToId) = candidate;

        var newEdges = graph.Edges
            .Select(e => ReferenceEquals(e, edge) ? edge with { ToNodeId = bypassToId, Rule = "self-correct/reroute" } : e)
            .ToList();

        // Defensive guard: NarrativeGraph ctor will reject self-loops + cycles, but we also do a
        // pre-check to provide a richer error message instead of a raw ArgumentException.
        if (string.Equals(edge.FromNodeId, bypassToId, StringComparison.Ordinal))
            throw new MutationException(
                context.ValidatorLabel,
                $"{LabelConst}: refusing to reroute '{edge.FromNodeId}->{edge.ToNodeId}' to a self-loop.");

        NarrativeGraph mutated;
        try
        {
            mutated = new NarrativeGraph(graph.Nodes, newEdges);
        }
        catch (ArgumentException ex)
        {
            throw new MutationException(
                context.ValidatorLabel,
                $"{LabelConst}: rerouting '{edge.FromNodeId}->{edge.ToNodeId}' to '{bypassToId}' would break graph invariants.",
                ex);
        }

        return new MutationResult(
            MutatedGraph: mutated,
            MutatorLabel: Label,
            Description:
                $"Rerouted soft edge '{edge.FromNodeId}->{edge.ToNodeId}' → '{edge.FromNodeId}->{bypassToId}' " +
                $"to bypass calm beat (trigger: {context.ValidatorLabel}).",
            AffectedNodeIds: new[] { edge.FromNodeId, edge.ToNodeId, bypassToId }.Distinct().OrderBy(s => s, StringComparer.Ordinal).ToArray());
    }

    /// <summary>
    /// Find a soft edge into a calm-emotion target whose successor in the
    /// original DAG can serve as the bypass. Returns <c>null</c> if no such
    /// rewrite is structurally available.
    /// </summary>
    private static (NarrativeEdge edge, string bypassToId)? ResolveCandidate(NarrativeGraph graph)
    {
        foreach (var edge in graph.Edges
                     .Where(e => e.Dependency == DependencyKind.Soft)
                     .OrderBy(e => e.FromNodeId, StringComparer.Ordinal)
                     .ThenBy(e => e.ToNodeId, StringComparer.Ordinal))
        {
            var target = graph.NodeById[edge.ToNodeId];
            if (!IsCalmCoded(target)) continue;

            // Find a successor of the target to bypass into. Pick deterministically.
            var bypass = graph.OutgoingEdges[target.Id]
                .OrderBy(e => e.ToNodeId, StringComparer.Ordinal)
                .Select(e => e.ToNodeId)
                .FirstOrDefault(id => !string.Equals(id, edge.FromNodeId, StringComparison.Ordinal));

            if (bypass is null) continue;
            return (edge, bypass);
        }
        return null;
    }

    private static bool IsCalmCoded(NarrativeNode n) =>
        n.Phase is NarrativePhase.Setup or NarrativePhase.Hook ||
        string.Equals(n.Emotion, "calm", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(n.Emotion, "neutral", StringComparison.OrdinalIgnoreCase);
}
