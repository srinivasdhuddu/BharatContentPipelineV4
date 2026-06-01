using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record KdTreeRangeResult(
    int[] Indices,
    string Reason);

/// <summary>
/// 2-D kd-tree axis-aligned orthogonal range search. The tree is
/// built by recursive median splits alternating on x and y axes;
/// range queries return all input indices whose point lies inside
/// [xmin, xmax] x [ymin, ymax]. Pruning skips subtrees whose
/// bounding box is disjoint from the query rectangle.
/// </summary>
public static class KdTreeRangeSearch
{
    private const string Ns = "VL.cog.kdtree";

    private sealed record Node(int Index, int Axis, Node? Left, Node? Right);

    private static Node? Build(int[] idx, int lo, int hi, int axis, (double X, double Y)[] pts)
    {
        if (lo > hi) return null;
        int mid = (lo + hi) / 2;
        Array.Sort(idx, lo, hi - lo + 1, Comparer<int>.Create((a, b) =>
            (axis == 0 ? pts[a].X : pts[a].Y).CompareTo(axis == 0 ? pts[b].X : pts[b].Y)));
        return new Node(idx[mid], axis,
            Build(idx, lo, mid - 1, 1 - axis, pts),
            Build(idx, mid + 1, hi, 1 - axis, pts));
    }

    private static void Query(Node? node, (double X, double Y)[] pts, double xMin, double xMax, double yMin, double yMax, List<int> hits)
    {
        if (node is null) return;
        var p = pts[node.Index];
        if (p.X >= xMin && p.X <= xMax && p.Y >= yMin && p.Y <= yMax) hits.Add(node.Index);
        double v = node.Axis == 0 ? p.X : p.Y;
        double lo = node.Axis == 0 ? xMin : yMin;
        double hi = node.Axis == 0 ? xMax : yMax;
        if (lo <= v) Query(node.Left, pts, xMin, xMax, yMin, yMax, hits);
        if (hi >= v) Query(node.Right, pts, xMin, xMax, yMin, yMax, hits);
    }

    public static KdTreeRangeResult Search((double X, double Y)[] points, double xMin, double xMax, double yMin, double yMax)
    {
        if (points is null) throw new ArgumentNullException(nameof(points));
        if (xMin > xMax || yMin > yMax) throw new ArgumentException("Empty rectangle.");
        var idx = new int[points.Length];
        for (int i = 0; i < points.Length; i++) idx[i] = i;
        var root = Build(idx, 0, points.Length - 1, 0, points);
        var hits = new List<int>();
        Query(root, points, xMin, xMax, yMin, yMax, hits);
        hits.Sort();
        return new KdTreeRangeResult(hits.ToArray(), $"{Ns} n={points.Length}, hits={hits.Count}");
    }
}
