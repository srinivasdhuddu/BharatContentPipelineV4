// ============================================================================
// LineageGraphBuilder — Innovation 5.9bq
// ============================================================================
// 91ST FUSION. The LINEAGE axis. Given a list of edges (parent → child)
// describing data derivation, build a lineage view:
//
//   - roots:       nodes with no incoming edge
//   - leaves:      nodes with no outgoing edge
//   - depth(n):    longest path from any root to n (roots → 0)
//
// Cycles raise. Per-node row gives Depth, ParentCount, ChildCount,
// IsRoot, IsLeaf. Reports rows ordered by Depth asc, Name asc.
//
// Pure: no I/O, no clock, no DI.
//
// Discipline: §I-2 pure projection · §I-3 math visible · §K rule #5.
// ============================================================================

using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record LineageEdge(string Parent, string Child)
{
    public string Parent { get; } = Validate(Parent, nameof(Parent));
    public string Child { get; } = Validate(Child, nameof(Child));

    private static string Validate(string v, string name) =>
        string.IsNullOrWhiteSpace(v) ? throw new ArgumentException($"{name} required.", name) : v;
}

public sealed record LineageNodeRow(
    string Name,
    int Depth,
    int ParentCount,
    int ChildCount,
    bool IsRoot,
    bool IsLeaf);

public sealed record LineageReport(
    int NodeCount,
    int EdgeCount,
    int RootCount,
    int LeafCount,
    int MaxDepth,
    IReadOnlyList<LineageNodeRow> Rows,
    string Reason);

public static class LineageGraphBuilder
{
    private const string Ns = "VL.cog.lineage";

    public static LineageReport Build(IEnumerable<LineageEdge> edges)
    {
        ArgumentNullException.ThrowIfNull(edges);
        var arr = edges.ToArray();

        var children = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        var parentCount = new Dictionary<string, int>(StringComparer.Ordinal);
        var nodes = new HashSet<string>(StringComparer.Ordinal);

        void Touch(string n)
        {
            nodes.Add(n);
            if (!children.ContainsKey(n)) children[n] = new List<string>();
            if (!parentCount.ContainsKey(n)) parentCount[n] = 0;
        }

        foreach (var e in arr)
        {
            if (e.Parent == e.Child)
                throw new ArgumentException($"Self-edge at '{e.Parent}'.");
            Touch(e.Parent);
            Touch(e.Child);
            children[e.Parent].Add(e.Child);
            parentCount[e.Child]++;
        }

        if (arr.Length == 0)
        {
            return new LineageReport(0, 0, 0, 0, 0, Array.Empty<LineageNodeRow>(),
                $"{Ns}: no edges; empty graph.");
        }

        // Compute depth via memoised DFS with cycle detection.
        var depth = new Dictionary<string, int>(StringComparer.Ordinal);
        var stack = new HashSet<string>(StringComparer.Ordinal);

        // Build reverse map (parents of n) for depth computation.
        var parents = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (var n in nodes) parents[n] = new List<string>();
        foreach (var e in arr) parents[e.Child].Add(e.Parent);

        int Compute(string n)
        {
            if (depth.TryGetValue(n, out var d)) return d;
            if (!stack.Add(n))
                throw new ArgumentException($"Cycle detected at '{n}'.");
            int best = 0;
            var ps = parents[n];
            if (ps.Count == 0) best = 0;
            else
            {
                int max = 0;
                foreach (var p in ps) max = Math.Max(max, Compute(p) + 1);
                best = max;
            }
            stack.Remove(n);
            depth[n] = best;
            return best;
        }

        foreach (var n in nodes) Compute(n);

        var rows = nodes
            .Select(n => new LineageNodeRow(
                n,
                depth[n],
                parentCount[n],
                children[n].Count,
                parentCount[n] == 0,
                children[n].Count == 0))
            .OrderBy(r => r.Depth)
            .ThenBy(r => r.Name, StringComparer.Ordinal)
            .ToList();

        int rootCount = rows.Count(r => r.IsRoot);
        int leafCount = rows.Count(r => r.IsLeaf);
        int maxDepth = rows.Max(r => r.Depth);

        string reason = $"{Ns}: {nodes.Count} node(s), {arr.Length} edge(s); roots={rootCount}, leaves={leafCount}, maxDepth={maxDepth}.";
        return new LineageReport(nodes.Count, arr.Length, rootCount, leafCount, maxDepth, rows, reason);
    }
}
