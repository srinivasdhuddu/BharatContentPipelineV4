using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record MarkovBlanketReport(
    int Target,
    IReadOnlyList<int> Parents,
    IReadOnlyList<int> Children,
    IReadOnlyList<int> Coparents,
    IReadOnlyList<int> Blanket,
    string Reason);

/// <summary>
/// Markov blanket of a node v in a directed acyclic graph: MB(v) = parents(v) ∪ children(v)
/// ∪ co-parents(children(v)) \ {v}. Conditioning on MB(v) renders v independent of all
/// other nodes (local Markov property).
/// </summary>
public static class MarkovBlanketProjector
{
    private const string Ns = "VL.cog.mblanket";

    public static MarkovBlanketReport Project(
        int nodeCount,
        IReadOnlyDictionary<int, IReadOnlyList<int>> parentsOf,
        int target)
    {
        if (nodeCount <= 0) throw new ArgumentOutOfRangeException(nameof(nodeCount));
        if (parentsOf is null) throw new ArgumentNullException(nameof(parentsOf));
        if (target < 0 || target >= nodeCount) throw new ArgumentOutOfRangeException(nameof(target));

        // Validate parents map.
        foreach (var kv in parentsOf)
        {
            if (kv.Key < 0 || kv.Key >= nodeCount) throw new ArgumentOutOfRangeException(nameof(parentsOf), "key out of range");
            if (kv.Value is null) throw new ArgumentException("parent list null", nameof(parentsOf));
            foreach (var p in kv.Value)
            {
                if (p < 0 || p >= nodeCount) throw new ArgumentOutOfRangeException(nameof(parentsOf), "parent id out of range");
                if (p == kv.Key) throw new ArgumentException("self-parent (cycle).", nameof(parentsOf));
            }
        }

        // DAG check via Kahn topological sort.
        var indeg = new int[nodeCount];
        var children = new List<int>[nodeCount];
        for (int i = 0; i < nodeCount; i++) children[i] = new List<int>();
        foreach (var kv in parentsOf)
        {
            int c = kv.Key;
            foreach (var p in kv.Value)
            {
                children[p].Add(c);
                indeg[c]++;
            }
        }
        var q = new Queue<int>();
        for (int i = 0; i < nodeCount; i++) if (indeg[i] == 0) q.Enqueue(i);
        int processed = 0;
        var indegCopy = (int[])indeg.Clone();
        while (q.Count > 0)
        {
            int u = q.Dequeue();
            processed++;
            foreach (var c in children[u])
            {
                if (--indegCopy[c] == 0) q.Enqueue(c);
            }
        }
        if (processed != nodeCount) throw new ArgumentException("graph contains a cycle; not a DAG.", nameof(parentsOf));

        var parents = parentsOf.TryGetValue(target, out var pv) ? pv.Distinct().OrderBy(x => x).ToArray() : Array.Empty<int>();
        var kids = children[target].Distinct().OrderBy(x => x).ToArray();
        var copSet = new SortedSet<int>();
        foreach (var c in kids)
            if (parentsOf.TryGetValue(c, out var pc))
                foreach (var p in pc) if (p != target) copSet.Add(p);
        var coparents = copSet.ToArray();

        var blanketSet = new SortedSet<int>(parents);
        foreach (var k in kids) blanketSet.Add(k);
        foreach (var c in coparents) blanketSet.Add(c);
        blanketSet.Remove(target);

        return new MarkovBlanketReport(
            target,
            parents,
            kids,
            coparents,
            blanketSet.ToArray(),
            $"{Ns}: MB({target}) = parents ∪ children ∪ co-parents \\ {{v}}; |MB|={blanketSet.Count}.");
    }
}
