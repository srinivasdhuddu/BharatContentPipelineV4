// Bharat Cinema OS · E16.D4 — Story path candidate + search.

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Numerics;
using SharedLibrary.Intelligence.StoryDiscover.V1.Edge;
using SharedLibrary.Intelligence.StoryDiscover.V1.Graph;

namespace SharedLibrary.Intelligence.StoryDiscover.V1.Search;

public sealed record PathCandidate(
    ImmutableArray<string> PathNodeIds,
    long ScoreMicro);

public static class StoryPathSearch
{
    public const string Ns = "cinema.story.discover.search";

    public static ImmutableArray<PathCandidate> RankPaths(
        StoryGraph graph,
        string rootNodeId,
        int maxDepth,
        BigInteger eExp,
        BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(graph);
        if (!StoryGraphSigner.Verify(graph, eExp, n))
            throw new InvalidOperationException(Reason("graph-unsigned"));
        if (maxDepth <= 0)
            throw new InvalidOperationException(Reason("max-depth-non-positive"));
        if (!graph.Nodes.Any(n2 => string.Equals(n2.NodeId, rootNodeId, StringComparison.Ordinal)))
            throw new InvalidOperationException(Reason("root-missing"));

        // Build deterministic adjacency: for each from-node, list of edges
        // sorted by (to-node-id ordinal, kind, weight) for stability.
        var adj = new Dictionary<string, List<StoryEdge>>(StringComparer.Ordinal);
        foreach (var e in graph.Edges)
        {
            if (!adj.TryGetValue(e.FromNodeId, out var list))
            {
                list = new List<StoryEdge>();
                adj[e.FromNodeId] = list;
            }
            list.Add(e);
        }
        foreach (var key in adj.Keys.ToArray())
        {
            adj[key] = adj[key]
                .OrderBy(x => x.ToNodeId, StringComparer.Ordinal)
                .ThenBy(x => x.KindTag, StringComparer.Ordinal)
                .ThenBy(x => x.WeightMicro)
                .ToList();
        }

        var results = new List<PathCandidate>();
        var startNodes = ImmutableArray.Create(rootNodeId);
        var visited = ImmutableHashSet.Create(StringComparer.Ordinal, rootNodeId);
        // Queue of (path, score, visited)
        var queue = new Queue<(ImmutableArray<string> Path, long Score, ImmutableHashSet<string> Visited)>();
        queue.Enqueue((startNodes, 0L, visited));

        while (queue.Count > 0)
        {
            var (path, score, vis) = queue.Dequeue();
            var current = path[^1];
            var edgesFromHere = adj.TryGetValue(current, out var es) ? es : null;
            var edgeCount = path.Length - 1;
            var canExtend = edgesFromHere is { Count: > 0 } && edgeCount < maxDepth;

            // Determine extensions to unvisited neighbours.
            var extensions = canExtend
                ? edgesFromHere!.Where(e => !vis.Contains(e.ToNodeId)).ToList()
                : new List<StoryEdge>();

            if (extensions.Count == 0)
            {
                // Terminal path. Only record if it advanced from root (length >= 1) so root-only graphs still emit it for inspection.
                results.Add(new PathCandidate(path, score));
                continue;
            }

            foreach (var e in extensions)
            {
                var nextPath = path.Add(e.ToNodeId);
                var nextScore = score + e.WeightMicro;
                var nextVis = vis.Add(e.ToNodeId);
                queue.Enqueue((nextPath, nextScore, nextVis));
            }
        }

        return results
            .OrderByDescending(p => p.ScoreMicro)
            .ThenBy(p => string.Join('|', p.PathNodeIds), StringComparer.Ordinal)
            .ToImmutableArray();
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
