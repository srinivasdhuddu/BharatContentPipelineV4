using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record ComponentEdge(string A, string B)
{
    public string A { get; } = string.IsNullOrWhiteSpace(A)
        ? throw new ArgumentException("A required.", nameof(A)) : A;
    public string B { get; } = string.IsNullOrWhiteSpace(B)
        ? throw new ArgumentException("B required.", nameof(B)) : B;
}

public sealed record ComponentRow(int ComponentId, int Size, IReadOnlyList<string> Members);

public sealed record ConnectedComponentReport(
    int NodeCount,
    int EdgeCount,
    int ComponentCount,
    int LargestSize,
    IReadOnlyList<ComponentRow> Components,
    string Reason);

public static class ConnectedComponentFinder
{
    private const string Ns = "VL.cog.cc";

    public static ConnectedComponentReport Find(
        IReadOnlyList<string> nodes,
        IReadOnlyList<ComponentEdge> edges)
    {
        if (nodes is null) throw new ArgumentNullException(nameof(nodes));
        if (edges is null) throw new ArgumentNullException(nameof(edges));

        var nodeSet = new HashSet<string>(StringComparer.Ordinal);
        var nodeList = new List<string>();
        foreach (var n in nodes)
        {
            if (string.IsNullOrWhiteSpace(n))
                throw new ArgumentException("Node id required.", nameof(nodes));
            if (nodeSet.Add(n)) nodeList.Add(n);
        }

        // Union-Find with path-halving + union-by-rank.
        var idx = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var i = 0; i < nodeList.Count; i++) idx[nodeList[i]] = i;
        var parent = Enumerable.Range(0, nodeList.Count).ToArray();
        var rank = new int[nodeList.Count];

        int Find(int x)
        {
            while (parent[x] != x)
            {
                parent[x] = parent[parent[x]];
                x = parent[x];
            }
            return x;
        }

        void Union(int a, int b)
        {
            var ra = Find(a);
            var rb = Find(b);
            if (ra == rb) return;
            if (rank[ra] < rank[rb]) (ra, rb) = (rb, ra);
            parent[rb] = ra;
            if (rank[ra] == rank[rb]) rank[ra] += 1;
        }

        foreach (var e in edges)
        {
            if (!idx.TryGetValue(e.A, out var ia))
                throw new ArgumentException($"Edge.A '{e.A}' not in nodes.", nameof(edges));
            if (!idx.TryGetValue(e.B, out var ib))
                throw new ArgumentException($"Edge.B '{e.B}' not in nodes.", nameof(edges));
            Union(ia, ib);
        }

        // Group by root, preserving first-seen root order for stable component IDs.
        var rootOrder = new List<int>();
        var bucket = new Dictionary<int, List<string>>();
        for (var i = 0; i < nodeList.Count; i++)
        {
            var r = Find(i);
            if (!bucket.TryGetValue(r, out var list))
            {
                list = new List<string>();
                bucket[r] = list;
                rootOrder.Add(r);
            }
            list.Add(nodeList[i]);
        }

        var rows = new List<ComponentRow>(rootOrder.Count);
        var largest = 0;
        for (var c = 0; c < rootOrder.Count; c++)
        {
            var members = bucket[rootOrder[c]];
            if (members.Count > largest) largest = members.Count;
            rows.Add(new ComponentRow(c, members.Count, members));
        }

        return new ConnectedComponentReport(
            nodeList.Count,
            edges.Count,
            rows.Count,
            largest,
            rows,
            $"{Ns}: {rows.Count} component(s), largest={largest}");
    }
}
