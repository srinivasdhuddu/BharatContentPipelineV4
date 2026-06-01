using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record CentralityEdge(string A, string B)
{
    public string A { get; } = string.IsNullOrWhiteSpace(A)
        ? throw new ArgumentException("A required.", nameof(A)) : A;
    public string B { get; } = string.IsNullOrWhiteSpace(B)
        ? throw new ArgumentException("B required.", nameof(B)) : B;
}

public sealed record CentralityRow(
    string Node,
    int Degree,
    double DegreeCentrality,
    double Closeness,
    int ReachableCount);

public sealed record CentralityReport(
    int NodeCount,
    int EdgeCount,
    string TopByDegree,
    string TopByCloseness,
    IReadOnlyList<CentralityRow> Rows,
    string Reason);

public static class CentralityScorer
{
    private const string Ns = "VL.cog.centrality";

    public static CentralityReport Score(
        IReadOnlyList<string> nodes,
        IReadOnlyList<CentralityEdge> edges)
    {
        if (nodes is null) throw new ArgumentNullException(nameof(nodes));
        if (edges is null) throw new ArgumentNullException(nameof(edges));
        if (nodes.Count == 0) throw new ArgumentException("At least 1 node required.", nameof(nodes));

        var nodeSet = new HashSet<string>(StringComparer.Ordinal);
        var nodeList = new List<string>();
        foreach (var nm in nodes)
        {
            if (string.IsNullOrWhiteSpace(nm))
                throw new ArgumentException("Node id required.", nameof(nodes));
            if (nodeSet.Add(nm)) nodeList.Add(nm);
        }

        var adj = nodeList.ToDictionary(n => n, _ => new HashSet<string>(StringComparer.Ordinal), StringComparer.Ordinal);
        foreach (var e in edges)
        {
            if (!adj.ContainsKey(e.A))
                throw new ArgumentException($"Edge.A '{e.A}' not in nodes.", nameof(edges));
            if (!adj.ContainsKey(e.B))
                throw new ArgumentException($"Edge.B '{e.B}' not in nodes.", nameof(edges));
            if (string.Equals(e.A, e.B, StringComparison.Ordinal)) continue; // ignore self-loops
            adj[e.A].Add(e.B);
            adj[e.B].Add(e.A);
        }

        var n = nodeList.Count;
        // BFS from each node — closeness = (reachable-1) / sum(d) for nodes with reach>1.
        var rows = new List<CentralityRow>(n);
        foreach (var src in nodeList)
        {
            var dist = new Dictionary<string, int>(StringComparer.Ordinal) { [src] = 0 };
            var q = new Queue<string>();
            q.Enqueue(src);
            long sum = 0;
            while (q.Count > 0)
            {
                var u = q.Dequeue();
                var du = dist[u];
                foreach (var v in adj[u])
                {
                    if (dist.ContainsKey(v)) continue;
                    dist[v] = du + 1;
                    sum += du + 1;
                    q.Enqueue(v);
                }
            }

            var deg = adj[src].Count;
            var degCent = n > 1 ? (double)deg / (n - 1) : 0.0;
            var reach = dist.Count;
            var closeness = sum > 0 ? (double)(reach - 1) / sum : 0.0;
            rows.Add(new CentralityRow(src, deg, degCent, closeness, reach));
        }

        var topDeg = rows.OrderByDescending(r => r.Degree)
                         .ThenBy(r => r.Node, StringComparer.Ordinal)
                         .First().Node;
        var topClose = rows.OrderByDescending(r => r.Closeness)
                           .ThenBy(r => r.Node, StringComparer.Ordinal)
                           .First().Node;

        return new CentralityReport(
            n,
            edges.Count,
            topDeg,
            topClose,
            rows,
            $"{Ns}: top-degree={topDeg}, top-closeness={topClose}");
    }
}
