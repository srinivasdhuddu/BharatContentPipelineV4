using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record PersistencePair(double Birth, double Death);

public sealed record PersistentHomologyResult(
    PersistencePair[] H0,
    int InfinitePairs,
    string Reason);

/// <summary>
/// Zeroth-order persistent homology H_0 of a Vietoris-Rips filtration on
/// a finite point cloud. Edges sorted by length act as a single-linkage
/// elder-rule merge sequence: each merge of two distinct components kills
/// a connected-component class born at filtration value 0; a unique
/// infinite generator survives. Equivalent to the MST barcode.
/// </summary>
public static class PersistentHomologyZeroth
{
    private const string Ns = "VL.cog.ph0";

    public static PersistentHomologyResult Compute(double[,] points)
    {
        if (points is null) throw new ArgumentNullException(nameof(points));
        int n = points.GetLength(0), d = points.GetLength(1);
        if (n == 0) throw new ArgumentException("points must be non-empty.", nameof(points));

        var edges = new List<(double w, int a, int b)>();
        for (int i = 0; i < n; i++)
            for (int j = i + 1; j < n; j++)
            {
                double s = 0;
                for (int k = 0; k < d; k++) { double diff = points[i, k] - points[j, k]; s += diff * diff; }
                edges.Add((Math.Sqrt(s), i, j));
            }
        edges.Sort((x, y) => x.w.CompareTo(y.w));

        var parent = new int[n];
        var rank = new int[n];
        for (int i = 0; i < n; i++) parent[i] = i;
        int Find(int x) { while (parent[x] != x) { parent[x] = parent[parent[x]]; x = parent[x]; } return x; }

        var pairs = new List<PersistencePair>();
        foreach (var (w, a, b) in edges)
        {
            int ra = Find(a), rb = Find(b);
            if (ra == rb) continue;
            // Elder rule: the younger component dies at w.
            pairs.Add(new PersistencePair(0.0, w));
            if (rank[ra] < rank[rb]) parent[ra] = rb;
            else if (rank[ra] > rank[rb]) parent[rb] = ra;
            else { parent[rb] = ra; rank[ra]++; }
        }

        var roots = new HashSet<int>();
        for (int i = 0; i < n; i++) roots.Add(Find(i));
        int infinite = roots.Count;

        return new PersistentHomologyResult(
            pairs.ToArray(), infinite,
            $"{Ns} n={n}, finite-pairs={pairs.Count}, infinite={infinite}");
    }
}
