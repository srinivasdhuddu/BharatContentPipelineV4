using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record JunctionTreeReport(
    IReadOnlyList<int[]> Cliques,
    IReadOnlyList<(int A, int B, int[] Separator)> Edges,
    IReadOnlyList<(int U, int V)> FillIns,
    string Reason);

/// <summary>
/// Junction-tree construction by node-elimination triangulation.
/// (1) Eliminate variables in the supplied order; for each, the eliminated node and its
/// current neighbours form a clique candidate; missing edges among neighbours are added
/// as fill-ins (triangulation).
/// (2) Maximal cliques are kept (drop any clique that is a strict subset of a later one).
/// (3) Junction tree built as a maximum-weight spanning tree over the clique graph,
/// where edge weight = |C_a ∩ C_b|. The running-intersection property holds for any MWST
/// over this weight (Jensen 1996).
/// </summary>
public static class JunctionTreeBuilder
{
    private const string Ns = "VL.cog.jtree";

    public static JunctionTreeReport Build(
        int nodeCount,
        IReadOnlyList<(int U, int V)> edges,
        IReadOnlyList<int> eliminationOrder)
    {
        if (nodeCount <= 0) throw new ArgumentOutOfRangeException(nameof(nodeCount));
        if (edges is null) throw new ArgumentNullException(nameof(edges));
        if (eliminationOrder is null) throw new ArgumentNullException(nameof(eliminationOrder));
        if (eliminationOrder.Count != nodeCount) throw new ArgumentException("eliminationOrder must list every node exactly once.", nameof(eliminationOrder));
        var seen = new HashSet<int>();
        foreach (var v in eliminationOrder)
        {
            if (v < 0 || v >= nodeCount) throw new ArgumentOutOfRangeException(nameof(eliminationOrder));
            if (!seen.Add(v)) throw new ArgumentException("eliminationOrder has duplicates.", nameof(eliminationOrder));
        }

        var adj = new HashSet<int>[nodeCount];
        for (int i = 0; i < nodeCount; i++) adj[i] = new HashSet<int>();
        foreach (var (u, v) in edges)
        {
            if (u < 0 || u >= nodeCount || v < 0 || v >= nodeCount) throw new ArgumentOutOfRangeException(nameof(edges));
            if (u == v) continue;
            adj[u].Add(v); adj[v].Add(u);
        }

        var fillIns = new List<(int, int)>();
        var alive = new bool[nodeCount];
        for (int i = 0; i < nodeCount; i++) alive[i] = true;

        var cliques = new List<int[]>();
        foreach (var v in eliminationOrder)
        {
            var nbrs = adj[v].Where(n => alive[n]).ToList();
            // Clique = {v} ∪ nbrs.
            var clique = new List<int>(nbrs.Count + 1) { v };
            clique.AddRange(nbrs);
            clique.Sort();
            cliques.Add(clique.ToArray());
            // Fill-in: connect every pair of alive neighbours.
            for (int i = 0; i < nbrs.Count; i++)
                for (int j = i + 1; j < nbrs.Count; j++)
                {
                    int a = nbrs[i], b = nbrs[j];
                    if (!adj[a].Contains(b))
                    {
                        adj[a].Add(b); adj[b].Add(a);
                        fillIns.Add((Math.Min(a, b), Math.Max(a, b)));
                    }
                }
            alive[v] = false;
        }

        // Drop non-maximal cliques (strict subsets of any other).
        var maxCliques = new List<int[]>();
        for (int i = 0; i < cliques.Count; i++)
        {
            var ci = cliques[i];
            bool subsumed = false;
            for (int j = 0; j < cliques.Count; j++)
            {
                if (i == j) continue;
                var cj = cliques[j];
                if (cj.Length <= ci.Length) continue;
                if (IsStrictSubset(ci, cj)) { subsumed = true; break; }
            }
            if (!subsumed) maxCliques.Add(ci);
        }
        // Deduplicate identical clique sets.
        var uniq = new List<int[]>();
        foreach (var c in maxCliques)
        {
            if (!uniq.Any(u => u.Length == c.Length && u.SequenceEqual(c))) uniq.Add(c);
        }

        // Maximum-weight spanning tree on clique graph; weight = |intersect|.
        int n = uniq.Count;
        var jtEdges = new List<(int A, int B, int[] Separator)>();
        if (n > 1)
        {
            // Prim's algorithm with weights = -|intersect| (we want max).
            var inTree = new bool[n];
            var bestW = new int[n];
            var bestParent = new int[n];
            var bestSep = new int[n][];
            for (int i = 0; i < n; i++) { bestW[i] = -1; bestParent[i] = -1; }
            inTree[0] = true;
            for (int i = 1; i < n; i++)
            {
                var sep = Intersect(uniq[0], uniq[i]);
                bestW[i] = sep.Length;
                bestParent[i] = 0;
                bestSep[i] = sep;
            }
            for (int it = 1; it < n; it++)
            {
                int pick = -1, pickW = -1;
                for (int i = 0; i < n; i++)
                    if (!inTree[i] && bestW[i] > pickW) { pickW = bestW[i]; pick = i; }
                if (pick < 0) break;
                inTree[pick] = true;
                int a = Math.Min(bestParent[pick], pick);
                int b = Math.Max(bestParent[pick], pick);
                jtEdges.Add((a, b, bestSep[pick]));
                for (int i = 0; i < n; i++)
                    if (!inTree[i])
                    {
                        var sep = Intersect(uniq[pick], uniq[i]);
                        if (sep.Length > bestW[i]) { bestW[i] = sep.Length; bestParent[i] = pick; bestSep[i] = sep; }
                    }
            }
        }

        return new JunctionTreeReport(
            uniq,
            jtEdges,
            fillIns,
            $"{Ns}: triangulated by elimination ({fillIns.Count} fill-ins); {uniq.Count} max-cliques; MWST on |intersect| satisfies running-intersection.");
    }

    private static bool IsStrictSubset(int[] a, int[] b)
    {
        // a, b sorted distinct; strict means a ⊂ b and a != b.
        if (a.Length >= b.Length) return false;
        int i = 0, j = 0;
        while (i < a.Length && j < b.Length)
        {
            if (a[i] == b[j]) { i++; j++; }
            else if (a[i] > b[j]) j++;
            else return false;
        }
        return i == a.Length;
    }

    private static int[] Intersect(int[] a, int[] b)
    {
        var list = new List<int>();
        int i = 0, j = 0;
        while (i < a.Length && j < b.Length)
        {
            if (a[i] == b[j]) { list.Add(a[i]); i++; j++; }
            else if (a[i] < b[j]) i++;
            else j++;
        }
        return list.ToArray();
    }
}
