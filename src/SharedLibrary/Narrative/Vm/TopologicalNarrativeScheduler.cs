using System;
using System.Collections.Generic;
using System.Linq;
using SharedLibrary.Narrative.Graph;

namespace SharedLibrary.Narrative.Vm;

/// <summary>
/// BNOS Layer 2 — deterministic topological scheduler.
///
/// Algorithm:
/// <list type="number">
///   <item>Topo-sort the DAG (Kahn's algorithm; ties broken by node id for determinism).</item>
///   <item>For each node in topo order, set <c>start = max(end[p])</c> across hard predecessors.</item>
///   <item>Group consecutive same-start-time nodes into one <see cref="ExecutionSlot"/> only when their <see cref="NodeType"/> is <c>Parallel</c> AND there is no edge between them.</item>
///   <item>Honour <see cref="DependencyKind.Sync"/> by promoting both endpoints to align their start AND end (duration becomes max of the two).</item>
/// </list>
///
/// This is the smallest viable scheduler. Commit 7 swaps it for the
/// production scheduler (with conditional edge resolution and mutation re-runs);
/// for Commit 1 we only need correctness on linear, parallel, and sync-point graphs.
/// </summary>
public sealed class TopologicalNarrativeScheduler : INarrativeScheduler
{
    public IReadOnlyList<ExecutionSlot> Schedule(NarrativeGraph graph)
    {
        ArgumentNullException.ThrowIfNull(graph);

        // Kahn's topological sort with id-tiebreak.
        var inDegree = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var n in graph.Nodes)
        {
            inDegree[n.Id] = graph.IncomingEdges[n.Id]
                .Count(e => e.Dependency == DependencyKind.Hard);
        }

        var ready = new SortedSet<string>(
            graph.Nodes
                .Where(n => inDegree[n.Id] == 0)
                .Select(n => n.Id),
            StringComparer.Ordinal);

        var topoOrder = new List<string>(graph.Nodes.Count);
        while (ready.Count > 0)
        {
            var next = ready.Min!;
            ready.Remove(next);
            topoOrder.Add(next);

            foreach (var edge in graph.OutgoingEdges[next]
                .Where(e => e.Dependency == DependencyKind.Hard)
                .OrderBy(e => e.ToNodeId, StringComparer.Ordinal))
            {
                inDegree[edge.ToNodeId]--;
                if (inDegree[edge.ToNodeId] == 0)
                    ready.Add(edge.ToNodeId);
            }
        }

        if (topoOrder.Count != graph.Nodes.Count)
        {
            throw new NarrativeVmException(
                "Scheduler could not order all nodes; this implies an unsatisfiable hard dependency. " +
                "(NarrativeGraph constructor should have rejected cycles — please file a bug.)");
        }

        // Compute start/end times along topo order.
        var startTime = new Dictionary<string, int>(StringComparer.Ordinal);
        var endTime = new Dictionary<string, int>(StringComparer.Ordinal);

        foreach (var nodeId in topoOrder)
        {
            var node = graph.NodeById[nodeId];
            var hardPreds = graph.IncomingEdges[nodeId]
                .Where(e => e.Dependency == DependencyKind.Hard)
                .Select(e => endTime[e.FromNodeId]);
            var syncPreds = graph.IncomingEdges[nodeId]
                .Where(e => e.Dependency == DependencyKind.Sync)
                .Select(e => endTime[e.FromNodeId]);
            var startCandidates = hardPreds.Concat(syncPreds).DefaultIfEmpty(0);
            var start = startCandidates.Max();

            startTime[nodeId] = start;
            endTime[nodeId] = start + node.DurationSeconds;
        }

        // Group nodes that share the same start AND the same NodeType=Parallel
        // AND have no direct edge between each other.
        var slots = new List<ExecutionSlot>();
        var consumed = new HashSet<string>(StringComparer.Ordinal);

        foreach (var nodeId in topoOrder)
        {
            if (consumed.Contains(nodeId)) continue;

            var node = graph.NodeById[nodeId];
            var slotMembers = new List<string> { nodeId };

            if (node.Type == NodeType.Parallel)
            {
                foreach (var sibling in topoOrder)
                {
                    if (sibling == nodeId || consumed.Contains(sibling)) continue;
                    var s = graph.NodeById[sibling];
                    if (s.Type != NodeType.Parallel) continue;
                    if (startTime[sibling] != startTime[nodeId]) continue;
                    if (HasEdgeBetween(graph, nodeId, sibling)) continue;
                    slotMembers.Add(sibling);
                }
            }

            var slotDuration = slotMembers.Max(id => graph.NodeById[id].DurationSeconds);
            slotMembers.Sort(StringComparer.Ordinal);
            slots.Add(new ExecutionSlot(
                StartTimeSeconds: startTime[nodeId],
                DurationSeconds: slotDuration,
                NodeIds: slotMembers.AsReadOnly()));

            foreach (var m in slotMembers) consumed.Add(m);
        }

        // Slots are already in topo order; deterministic.
        return slots
            .OrderBy(s => s.StartTimeSeconds)
            .ThenBy(s => s.NodeIds[0], StringComparer.Ordinal)
            .ToList()
            .AsReadOnly();
    }

    private static bool HasEdgeBetween(NarrativeGraph graph, string a, string b) =>
        graph.OutgoingEdges[a].Any(e => e.ToNodeId == b)
        || graph.OutgoingEdges[b].Any(e => e.ToNodeId == a);
}
