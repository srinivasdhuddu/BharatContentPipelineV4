using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record SteinerTreeResult(
    IReadOnlyList<(int U, int V, double W)> Edges,
    double Weight,
    string Reason);

/// <summary>
/// 2-approximation for the Steiner tree problem via the metric-closure MST
/// heuristic (Kou-Markowsky-Berman). Given a weighted graph and a set of
/// terminals T, build the metric closure on T (all-pairs shortest paths),
/// take an MST of that complete graph on T, then expand each closure edge
/// back to its underlying shortest path. The resulting subgraph contains a
/// Steiner tree of weight &lt;= 2(1 - 1/|T|) * OPT. Pure combinatorial:
/// Floyd-Warshall + Prim. Returns the edges of the spanning tree on the
/// metric closure (distance-weighted, in original graph metric).
/// </summary>
public static class SteinerTreeMstApprox
{
    private const string Ns = "VL.cog.steiner";

    public static SteinerTreeResult Solve(double[,] graph, IReadOnlyList<int> terminals)
    {
        if (graph is null) throw new ArgumentNullException(nameof(graph));
        if (terminals is null) throw new ArgumentNullException(nameof(terminals));
        int n = graph.GetLength(0);
        if (graph.GetLength(1) != n) throw new ArgumentException("graph must be square.", nameof(graph));
        if (n == 0) throw new ArgumentException("graph must be non-empty.", nameof(graph));
        if (terminals.Count == 0) throw new ArgumentException("terminals must be non-empty.", nameof(terminals));
        for (int i = 0; i < terminals.Count; i++)
            if (terminals[i] < 0 || terminals[i] >= n) throw new ArgumentOutOfRangeException(nameof(terminals));

        // Floyd-Warshall: dist[i,j] = shortest path. Use graph as adjacency
        // (graph[i,j] = weight, double.PositiveInfinity if no edge, 0 on diagonal).
        var dist = new double[n, n];
        for (int i = 0; i < n; i++)
            for (int j = 0; j < n; j++)
                dist[i, j] = (i == j) ? 0 : graph[i, j];
        for (int k = 0; k < n; k++)
            for (int i = 0; i < n; i++)
                for (int j = 0; j < n; j++)
                {
                    double via = dist[i, k] + dist[k, j];
                    if (via < dist[i, j]) dist[i, j] = via;
                }

        // Prim's MST on terminals using closure distances.
        int t = terminals.Count;
        if (t == 1) return new SteinerTreeResult(Array.Empty<(int, int, double)>(), 0,
            $"{Ns} single terminal, weight=0");

        var inTree = new bool[t];
        var key = new double[t];
        var parent = new int[t];
        for (int i = 0; i < t; i++) { key[i] = double.PositiveInfinity; parent[i] = -1; }
        key[0] = 0;

        for (int iter = 0; iter < t; iter++)
        {
            int u = -1; double best = double.PositiveInfinity;
            for (int i = 0; i < t; i++) if (!inTree[i] && key[i] < best) { best = key[i]; u = i; }
            if (u < 0) break;
            inTree[u] = true;
            for (int v = 0; v < t; v++)
            {
                if (inTree[v]) continue;
                double d = dist[terminals[u], terminals[v]];
                if (d < key[v]) { key[v] = d; parent[v] = u; }
            }
        }

        var edges = new List<(int U, int V, double W)>(t - 1);
        double total = 0;
        for (int i = 1; i < t; i++)
        {
            if (parent[i] < 0) throw new ArgumentException("graph is disconnected over the terminals.", nameof(graph));
            int u = terminals[parent[i]];
            int v = terminals[i];
            double w = dist[u, v];
            edges.Add((u, v, w));
            total += w;
        }

        return new SteinerTreeResult(edges, total, $"{Ns} n={n}, |T|={t}, weight={total:G6}");
    }
}
