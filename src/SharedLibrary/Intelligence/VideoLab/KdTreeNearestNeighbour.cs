using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record KdTree(
    IReadOnlyList<Point2D> Points,
    int[] LeftChild,
    int[] RightChild,
    int[] Axis,
    int Root);

public sealed record KdNearestResult(int Index, double Distance, string Reason);

/// <summary>
/// 2D kd-tree with axis alternation by depth (x, y, x, ...).
/// Build is O(n log^2 n); nearest-neighbour query is O(log n) on balanced data
/// using axis-aligned pruning: descend the near subtree first, then prune the
/// far subtree if (q[axis] - p[axis])^2 >= current best squared distance.
/// </summary>
public static class KdTreeNearestNeighbour
{
    private const string Ns = "VL.cog.kdtree";

    public static KdTree Build(IReadOnlyList<Point2D> points)
    {
        if (points is null) throw new ArgumentNullException(nameof(points));
        if (points.Count == 0)
            throw new ArgumentException("at least one point required.", nameof(points));

        int n = points.Count;
        int[] L = new int[n], R = new int[n], A = new int[n];
        for (int i = 0; i < n; i++) { L[i] = -1; R[i] = -1; }
        int[] idx = Enumerable.Range(0, n).ToArray();
        int root = BuildRec(points, idx, 0, n, 0, L, R, A);
        return new KdTree(points, L, R, A, root);
    }

    private static int BuildRec(
        IReadOnlyList<Point2D> pts, int[] idx, int lo, int hi, int depth,
        int[] L, int[] R, int[] A)
    {
        if (lo >= hi) return -1;
        int axis = depth % 2;
        Array.Sort(idx, lo, hi - lo,
            Comparer<int>.Create((a, b) =>
                axis == 0 ? pts[a].X.CompareTo(pts[b].X) : pts[a].Y.CompareTo(pts[b].Y)));
        int mid = (lo + hi) / 2;
        int node = idx[mid];
        A[node] = axis;
        L[node] = BuildRec(pts, idx, lo, mid, depth + 1, L, R, A);
        R[node] = BuildRec(pts, idx, mid + 1, hi, depth + 1, L, R, A);
        return node;
    }

    public static KdNearestResult NearestNeighbour(KdTree tree, Point2D query)
    {
        if (tree is null) throw new ArgumentNullException(nameof(tree));
        if (query is null) throw new ArgumentNullException(nameof(query));
        int best = -1;
        double bestSq = double.PositiveInfinity;
        Search(tree, tree.Root, query, ref best, ref bestSq);
        return new KdNearestResult(best, Math.Sqrt(bestSq),
            $"{Ns} kd-NN; n={tree.Points.Count}, idx={best}");
    }

    private static void Search(KdTree t, int node, Point2D q, ref int best, ref double bestSq)
    {
        if (node < 0) return;
        var p = t.Points[node];
        double dx = p.X - q.X, dy = p.Y - q.Y;
        double d2 = dx * dx + dy * dy;
        if (d2 < bestSq) { bestSq = d2; best = node; }

        int axis = t.Axis[node];
        double diff = axis == 0 ? q.X - p.X : q.Y - p.Y;
        int near = diff < 0 ? t.LeftChild[node] : t.RightChild[node];
        int far = diff < 0 ? t.RightChild[node] : t.LeftChild[node];
        Search(t, near, q, ref best, ref bestSq);
        if (diff * diff < bestSq) Search(t, far, q, ref best, ref bestSq);
    }
}
