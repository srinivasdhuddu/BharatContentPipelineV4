using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record CutEdge(string A, string B)
{
    public string A { get; } = string.IsNullOrWhiteSpace(A)
        ? throw new ArgumentException("A required.", nameof(A)) : A;
    public string B { get; } = string.IsNullOrWhiteSpace(B)
        ? throw new ArgumentException("B required.", nameof(B)) : B;
}

public sealed record BridgeEdge(string A, string B);

public sealed record CutVertexReport(
    int NodeCount,
    int EdgeCount,
    IReadOnlyList<string> Articulations,
    IReadOnlyList<BridgeEdge> Bridges,
    string Reason);

public static class CutVertexDetector
{
    private const string Ns = "VL.cog.cut";

    public static CutVertexReport Detect(
        IReadOnlyList<string> nodes,
        IReadOnlyList<CutEdge> edges)
    {
        if (nodes is null) throw new ArgumentNullException(nameof(nodes));
        if (edges is null) throw new ArgumentNullException(nameof(edges));

        var nodeSet = new HashSet<string>(StringComparer.Ordinal);
        var nodeList = new List<string>();
        foreach (var nm in nodes)
        {
            if (string.IsNullOrWhiteSpace(nm))
                throw new ArgumentException("Node id required.", nameof(nodes));
            if (nodeSet.Add(nm)) nodeList.Add(nm);
        }

        var idx = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var i = 0; i < nodeList.Count; i++) idx[nodeList[i]] = i;
        var n = nodeList.Count;

        // Adjacency stores (neighbour, edgeId). Tracking edgeId (not parent vertex) lets the
        // parent-edge skip survive parallel edges — a true second edge between u and v is
        // a real cycle, not the spanning-tree parent.
        var adj = new List<(int To, int EdgeId)>[n];
        for (var i = 0; i < n; i++) adj[i] = new List<(int, int)>();
        var eid = 0;
        foreach (var e in edges)
        {
            if (!idx.TryGetValue(e.A, out var ia))
                throw new ArgumentException($"Edge.A '{e.A}' not in nodes.", nameof(edges));
            if (!idx.TryGetValue(e.B, out var ib))
                throw new ArgumentException($"Edge.B '{e.B}' not in nodes.", nameof(edges));
            if (ia != ib)
            {
                adj[ia].Add((ib, eid));
                adj[ib].Add((ia, eid));
            }
            eid++;
        }

        // Tarjan articulation + bridge DFS:
        //   low[u] = min( disc[u], disc[w] for back-edge (u,w), low[v] for tree-child v )
        //   non-root u is articulation iff some tree-child v has low[v] >= disc[u]
        //   root is articulation iff its DFS tree has >= 2 children
        //   edge (u,v) is a bridge iff low[v] > disc[u]
        var disc = new int[n];
        var low = new int[n];
        for (var i = 0; i < n; i++) { disc[i] = -1; low[i] = -1; }
        var isArt = new bool[n];
        var bridges = new List<BridgeEdge>();
        var timer = 0;

        void Dfs(int u, int parentEdge, bool isRoot)
        {
            disc[u] = low[u] = timer++;
            var children = 0;
            foreach (var (v, eId) in adj[u])
            {
                if (eId == parentEdge) continue;
                if (disc[v] == -1)
                {
                    children++;
                    Dfs(v, eId, false);
                    if (low[v] < low[u]) low[u] = low[v];
                    if (!isRoot && low[v] >= disc[u]) isArt[u] = true;
                    if (low[v] > disc[u])
                        bridges.Add(new BridgeEdge(nodeList[u], nodeList[v]));
                }
                else
                {
                    if (disc[v] < low[u]) low[u] = disc[v];
                }
            }
            if (isRoot && children > 1) isArt[u] = true;
        }

        for (var s = 0; s < n; s++)
            if (disc[s] == -1) Dfs(s, -1, true);

        var arts = Enumerable.Range(0, n).Where(i => isArt[i]).Select(i => nodeList[i]).ToArray();

        return new CutVertexReport(
            n,
            edges.Count,
            arts,
            bridges,
            $"{Ns}: {arts.Length} articulation(s), {bridges.Count} bridge(s)");
    }
}
