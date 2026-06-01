using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record HappensBeforeEdge(string Before, string After)
{
    public string Before { get; } = string.IsNullOrWhiteSpace(Before)
        ? throw new ArgumentException("Before required.", nameof(Before)) : Before;
    public string After { get; } = string.IsNullOrWhiteSpace(After)
        ? throw new ArgumentException("After required.", nameof(After)) : After;
}

public sealed record HappensBeforePair(string Before, string After);

public sealed record ConcurrencyOrderingReport(
    int EventCount,
    int DirectEdgeCount,
    int TransitivePairCount,
    bool HasCycle,
    IReadOnlyList<HappensBeforePair> Pairs,
    IReadOnlyList<HappensBeforePair> Concurrent,
    string Reason);

public static class ConcurrencyOrderingProjector
{
    private const string Ns = "VL.cog.hb";

    /// <summary>
    /// Build the transitive closure of a happens-before relation over events.
    /// Two distinct events are concurrent iff neither precedes the other in the closure.
    /// A cycle in the directly-asserted edges is invalid (HB must be a strict partial order).
    /// </summary>
    public static ConcurrencyOrderingReport Project(
        IReadOnlyList<string> events,
        IReadOnlyList<HappensBeforeEdge> edges)
    {
        if (events is null) throw new ArgumentNullException(nameof(events));
        if (edges is null) throw new ArgumentNullException(nameof(edges));

        var nodeSet = new HashSet<string>(StringComparer.Ordinal);
        var nodeList = new List<string>();
        foreach (var ev in events)
        {
            if (string.IsNullOrWhiteSpace(ev))
                throw new ArgumentException("Event id required.", nameof(events));
            if (nodeSet.Add(ev)) nodeList.Add(ev);
        }

        var n = nodeList.Count;
        var idx = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var i = 0; i < n; i++) idx[nodeList[i]] = i;

        // reach[i,j] = true iff i precedes j (after closure).
        var reach = new bool[n, n];
        foreach (var e in edges)
        {
            if (!idx.TryGetValue(e.Before, out var a))
                throw new ArgumentException($"Edge.Before '{e.Before}' not in events.", nameof(edges));
            if (!idx.TryGetValue(e.After, out var b))
                throw new ArgumentException($"Edge.After '{e.After}' not in events.", nameof(edges));
            if (a == b)
                throw new ArgumentException("Self-edge violates strict partial order.", nameof(edges));
            reach[a, b] = true;
        }

        // Floyd–Warshall transitive closure: reach[i,j] |= reach[i,k] && reach[k,j].
        for (var k = 0; k < n; k++)
            for (var i = 0; i < n; i++)
                if (reach[i, k])
                    for (var j = 0; j < n; j++)
                        if (reach[k, j]) reach[i, j] = true;

        var hasCycle = false;
        for (var i = 0; i < n && !hasCycle; i++)
            if (reach[i, i]) hasCycle = true;

        var pairs = new List<HappensBeforePair>();
        var concurrent = new List<HappensBeforePair>();
        for (var i = 0; i < n; i++)
        {
            for (var j = 0; j < n; j++)
            {
                if (i == j) continue;
                if (reach[i, j])
                {
                    pairs.Add(new HappensBeforePair(nodeList[i], nodeList[j]));
                }
                else if (i < j && !reach[j, i])
                {
                    concurrent.Add(new HappensBeforePair(nodeList[i], nodeList[j]));
                }
            }
        }

        return new ConcurrencyOrderingReport(
            n,
            edges.Count,
            pairs.Count,
            hasCycle,
            pairs,
            concurrent,
            hasCycle
                ? $"{Ns}: cycle detected in HB relation"
                : $"{Ns}: {pairs.Count} ordered pair(s), {concurrent.Count} concurrent");
    }
}
