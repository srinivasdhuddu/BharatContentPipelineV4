// ============================================================================
// PartitionDetector — Innovation 5.9v
// ============================================================================
// 44TH FUSION. The CLUSTER-PARTITION axis. Given a list of node ids and
// the set of pairwise reachability edges, run a union-find to enumerate
// connected components and flag a partition (more than one component).
//
// Pure: no I/O, no clock, no DI.
//
// Discipline: §I-2 pure projection · §I-3 math visible · §K rule #5.
// ============================================================================

using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record ReachabilityEdge(string A, string B);

public sealed record PartitionComponent(int Index, IReadOnlyList<string> Nodes);

public sealed record PartitionReport(
    IReadOnlyList<PartitionComponent> Components,
    int ComponentCount,
    bool IsPartitioned,
    string LargestComponentLabel,
    int LargestComponentSize,
    string Reason);

public static class PartitionDetector
{
    private const string Ns = "VL.cog.partition";

    public static PartitionReport Detect(
        IReadOnlyList<string> nodes,
        IReadOnlyList<ReachabilityEdge> edges)
    {
        ArgumentNullException.ThrowIfNull(nodes);
        ArgumentNullException.ThrowIfNull(edges);

        if (nodes.Count == 0)
        {
            return new PartitionReport(
                Components: Array.Empty<PartitionComponent>(),
                ComponentCount: 0,
                IsPartitioned: false,
                LargestComponentLabel: string.Empty,
                LargestComponentSize: 0,
                Reason: $"{Ns}: empty node set.");
        }

        var indexOf = new Dictionary<string, int>(nodes.Count, StringComparer.Ordinal);
        for (int i = 0; i < nodes.Count; i++)
        {
            var n = nodes[i] ?? string.Empty;
            if (!indexOf.ContainsKey(n)) indexOf.Add(n, i);
        }

        var parent = new int[nodes.Count];
        for (int i = 0; i < parent.Length; i++) parent[i] = i;

        int Find(int x)
        {
            while (parent[x] != x) { parent[x] = parent[parent[x]]; x = parent[x]; }
            return x;
        }
        void Union(int a, int b)
        {
            var ra = Find(a); var rb = Find(b);
            if (ra != rb) parent[ra] = rb;
        }

        foreach (var e in edges)
        {
            if (e is null) throw new ArgumentException("Edge is null.", nameof(edges));
            if (!indexOf.TryGetValue(e.A ?? string.Empty, out var ia)) continue;
            if (!indexOf.TryGetValue(e.B ?? string.Empty, out var ib)) continue;
            Union(ia, ib);
        }

        var groups = new Dictionary<int, List<string>>();
        for (int i = 0; i < nodes.Count; i++)
        {
            var root = Find(i);
            if (!groups.TryGetValue(root, out var list))
            {
                list = new List<string>();
                groups[root] = list;
            }
            list.Add(nodes[i] ?? string.Empty);
        }

        var components = groups
            .OrderByDescending(g => g.Value.Count)
            .ThenBy(g => g.Value[0], StringComparer.Ordinal)
            .Select((g, idx) => new PartitionComponent(
                idx,
                (IReadOnlyList<string>)g.Value
                    .OrderBy(s => s, StringComparer.Ordinal)
                    .ToArray()))
            .ToArray();

        var largest = components[0];
        return new PartitionReport(
            Components: components,
            ComponentCount: components.Length,
            IsPartitioned: components.Length > 1,
            LargestComponentLabel: largest.Nodes[0],
            LargestComponentSize: largest.Nodes.Count,
            Reason: $"{Ns}: {components.Length} component(s); partitioned={components.Length > 1}.");
    }
}
