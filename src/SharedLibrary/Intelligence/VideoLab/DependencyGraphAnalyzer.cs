// ============================================================================
// DependencyGraphAnalyzer — Innovation 5.9aw
// ============================================================================
// 71ST FUSION. The DEPENDENCY axis. Given a set of nodes and directed
// edges (from -> to meaning "from depends on to" / "to must complete
// before from"), validate the graph is a DAG and project a topological
// order using Kahn's algorithm.
//
// Reports: indegree per node, topological order (or empty when cyclic),
// cycle nodes (the residual when a cycle is detected), and edge count.
//
// Pure: no I/O, no clock, no DI.
//
// Discipline: §I-2 pure projection · §I-3 math visible · §K rule #5.
// ============================================================================

using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record GraphEdge(string From, string To)
{
    public string From { get; } = string.IsNullOrWhiteSpace(From)
        ? throw new ArgumentException("From required.", nameof(From))
        : From;
    public string To { get; } = string.IsNullOrWhiteSpace(To)
        ? throw new ArgumentException("To required.", nameof(To))
        : To;
}

public sealed record DependencyReport(
    int NodeCount,
    int EdgeCount,
    bool IsAcyclic,
    IReadOnlyList<string> TopologicalOrder,
    IReadOnlyList<string> CycleNodes,
    IReadOnlyDictionary<string, int> InDegree,
    string Reason);

public static class DependencyGraphAnalyzer
{
    private const string Ns = "VL.cog.depgraph";

    public static DependencyReport Analyze(IEnumerable<string> nodes, IEnumerable<GraphEdge> edges)
    {
        ArgumentNullException.ThrowIfNull(nodes);
        ArgumentNullException.ThrowIfNull(edges);

        var nodeSet = new SortedSet<string>(nodes, StringComparer.Ordinal);
        var edgeArr = edges.ToArray();

        // adj[from] = successors (i.e. nodes that depend on `from`'s targets)
        // For Kahn we want: indegree = number of unmet prerequisites.
        // "from depends on to" → edge from→to means "from needs to first".
        // So in the prereq graph we treat `to` as predecessor of `from`:
        // process `to` first, decrement indegree of `from`.
        var successors = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        var indegree = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var n in nodeSet)
        {
            successors[n] = new List<string>();
            indegree[n] = 0;
        }
        foreach (var e in edgeArr)
        {
            if (!nodeSet.Contains(e.From) || !nodeSet.Contains(e.To))
                throw new ArgumentException($"Edge references unknown node: {e.From}->{e.To}");
            // `to` is predecessor of `from`
            successors[e.To].Add(e.From);
            indegree[e.From]++;
        }

        var ready = new SortedSet<string>(
            indegree.Where(kv => kv.Value == 0).Select(kv => kv.Key),
            StringComparer.Ordinal);
        var localIn = new Dictionary<string, int>(indegree, StringComparer.Ordinal);
        var order = new List<string>(nodeSet.Count);

        while (ready.Count > 0)
        {
            var n = ready.Min!;
            ready.Remove(n);
            order.Add(n);
            foreach (var s in successors[n])
            {
                if (--localIn[s] == 0) ready.Add(s);
            }
        }

        bool acyclic = order.Count == nodeSet.Count;
        var cycle = acyclic
            ? Array.Empty<string>()
            : nodeSet.Where(n => localIn[n] > 0).ToArray();

        string reason = acyclic
            ? $"{Ns}: DAG validated; nodes={nodeSet.Count}, edges={edgeArr.Length}; topological order computed."
            : $"{Ns}: cycle detected; residual nodes={cycle.Length}.";

        return new DependencyReport(nodeSet.Count, edgeArr.Length, acyclic,
            acyclic ? order : Array.Empty<string>(), cycle, indegree, reason);
    }
}
