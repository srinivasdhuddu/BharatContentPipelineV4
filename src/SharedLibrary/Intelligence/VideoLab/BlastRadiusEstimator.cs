// ============================================================================
// BlastRadiusEstimator — Innovation 5.9az
// ============================================================================
// 74TH FUSION. The BLAST-RADIUS axis. Given a DAG and a failed node,
// project the set of downstream nodes that depend (transitively) on it.
// Edge from→to means "from depends on to", so a failure in `failed`
// propagates upward — to every node x such that there is a directed
// chain of "depends-on" edges starting at x and reaching `failed`.
//
// Algorithm: BFS over the reverse-prereq adjacency (successors), starting
// from `failed`. Result excludes `failed` itself and is reported as
// affected count, depth-1 fan-out, and ordered list (BFS traversal,
// names asc within a level).
//
// Pure: no I/O, no clock, no DI.
//
// Discipline: §I-2 pure projection · §I-3 math visible · §K rule #5.
// ============================================================================

using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record BlastRadiusReport(
    int NodeCount,
    string FailedNode,
    int AffectedCount,
    int DirectDependentCount,
    int MaxDepth,
    IReadOnlyList<string> Affected,
    IReadOnlyDictionary<string, int> DepthByNode,
    string Reason);

public static class BlastRadiusEstimator
{
    private const string Ns = "VL.cog.blastradius";

    public static BlastRadiusReport Estimate(IEnumerable<string> nodes, IEnumerable<GraphEdge> edges, string failedNode)
    {
        ArgumentNullException.ThrowIfNull(nodes);
        ArgumentNullException.ThrowIfNull(edges);
        if (string.IsNullOrWhiteSpace(failedNode))
            throw new ArgumentException("FailedNode required.", nameof(failedNode));

        var nodeSet = new HashSet<string>(nodes, StringComparer.Ordinal);
        if (!nodeSet.Contains(failedNode))
            throw new ArgumentException($"FailedNode '{failedNode}' not in node set.", nameof(failedNode));

        // dependents[to] = nodes that depend on `to`
        var dependents = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (var n in nodeSet) dependents[n] = new List<string>();
        foreach (var e in edges)
        {
            if (!nodeSet.Contains(e.From) || !nodeSet.Contains(e.To))
                throw new ArgumentException($"Edge references unknown node: {e.From}->{e.To}");
            dependents[e.To].Add(e.From);
        }

        var depth = new Dictionary<string, int>(StringComparer.Ordinal) { [failedNode] = 0 };
        var ordered = new List<string>();
        var queue = new Queue<string>();
        queue.Enqueue(failedNode);
        int directCount = 0;
        int maxDepth = 0;

        while (queue.Count > 0)
        {
            var cur = queue.Dequeue();
            int d = depth[cur];
            foreach (var dep in dependents[cur].OrderBy(x => x, StringComparer.Ordinal))
            {
                if (depth.ContainsKey(dep)) continue;
                depth[dep] = d + 1;
                if (d + 1 == 1) directCount++;
                if (d + 1 > maxDepth) maxDepth = d + 1;
                ordered.Add(dep);
                queue.Enqueue(dep);
            }
        }

        string reason = $"{Ns}: BFS from '{failedNode}' over {nodeSet.Count} node(s); affected={ordered.Count}, direct={directCount}, maxDepth={maxDepth}.";
        return new BlastRadiusReport(nodeSet.Count, failedNode, ordered.Count, directCount, maxDepth, ordered, depth, reason);
    }
}
