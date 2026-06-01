using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record TopoEdge(string From, string To)
{
    public string From { get; } = string.IsNullOrWhiteSpace(From)
        ? throw new ArgumentException("From required.", nameof(From)) : From;
    public string To { get; } = string.IsNullOrWhiteSpace(To)
        ? throw new ArgumentException("To required.", nameof(To)) : To;
}

public sealed record TopologicalOrderReport(
    int NodeCount,
    int EdgeCount,
    bool HasCycle,
    IReadOnlyList<string> Order,
    IReadOnlyList<string> CycleNodes,
    string Reason);

public static class TopologicalOrderer
{
    private const string Ns = "VL.cog.topo";

    public static TopologicalOrderReport Order(
        IReadOnlyList<string> nodes,
        IReadOnlyList<TopoEdge> edges)
    {
        if (nodes is null) throw new ArgumentNullException(nameof(nodes));
        if (edges is null) throw new ArgumentNullException(nameof(edges));

        // Dedup nodes preserving order, validate.
        var nodeSet = new HashSet<string>(StringComparer.Ordinal);
        var nodeList = new List<string>();
        foreach (var n in nodes)
        {
            if (string.IsNullOrWhiteSpace(n))
                throw new ArgumentException("Node id required.", nameof(nodes));
            if (nodeSet.Add(n)) nodeList.Add(n);
        }

        // Adjacency + in-degree.
        var adj = nodeList.ToDictionary(n => n, _ => new List<string>(), StringComparer.Ordinal);
        var indeg = nodeList.ToDictionary(n => n, _ => 0, StringComparer.Ordinal);
        foreach (var e in edges)
        {
            if (!adj.ContainsKey(e.From))
                throw new ArgumentException($"Edge.From '{e.From}' not in nodes.", nameof(edges));
            if (!adj.ContainsKey(e.To))
                throw new ArgumentException($"Edge.To '{e.To}' not in nodes.", nameof(edges));
            adj[e.From].Add(e.To);
            indeg[e.To] += 1;
        }

        // Kahn's algorithm — stable order preserved by initial-node order.
        var ready = new Queue<string>(nodeList.Where(n => indeg[n] == 0));
        var order = new List<string>(nodeList.Count);
        var workingIn = new Dictionary<string, int>(indeg, StringComparer.Ordinal);
        while (ready.Count > 0)
        {
            var u = ready.Dequeue();
            order.Add(u);
            foreach (var v in adj[u])
            {
                workingIn[v] -= 1;
                if (workingIn[v] == 0) ready.Enqueue(v);
            }
        }

        var hasCycle = order.Count != nodeList.Count;
        var cycleNodes = hasCycle
            ? (IReadOnlyList<string>)nodeList.Where(n => workingIn[n] > 0).ToArray()
            : Array.Empty<string>();

        var reason = hasCycle
            ? $"{Ns}: cycle detected, {cycleNodes.Count} node(s) unresolved"
            : $"{Ns}: linearised {order.Count} node(s)";
        return new TopologicalOrderReport(
            nodeList.Count,
            edges.Count,
            hasCycle,
            hasCycle ? Array.Empty<string>() : order,
            cycleNodes,
            reason);
    }
}
