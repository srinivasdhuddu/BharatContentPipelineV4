using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record ConvexHullResult(
    (double X, double Y)[] Hull,
    string Reason);

/// <summary>
/// Graham scan convex hull. Pick the lowest (then leftmost) point as
/// the pivot, sort the rest by polar angle about it, and walk the
/// sorted list maintaining a stack of points whose three-point turn
/// remains counter-clockwise (cross product &gt; 0). Runs in
/// O(n log n) due to the sort.
/// </summary>
public static class ConvexHullGrahamScan
{
    private const string Ns = "VL.cog.hull-graham";

    private static double Cross((double X, double Y) o, (double X, double Y) a, (double X, double Y) b)
        => (a.X - o.X) * (b.Y - o.Y) - (a.Y - o.Y) * (b.X - o.X);

    public static ConvexHullResult Compute((double X, double Y)[] points)
    {
        if (points is null) throw new ArgumentNullException(nameof(points));
        if (points.Length < 3) throw new ArgumentException("At least 3 points required.", nameof(points));

        int pivot = 0;
        for (int i = 1; i < points.Length; i++)
        {
            if (points[i].Y < points[pivot].Y ||
                (points[i].Y == points[pivot].Y && points[i].X < points[pivot].X))
                pivot = i;
        }
        var p0 = points[pivot];
        var rest = new List<(double X, double Y)>(points);
        rest.RemoveAt(pivot);
        rest.Sort((a, b) =>
        {
            double c = Cross(p0, a, b);
            if (Math.Abs(c) < 1e-12)
            {
                double da = (a.X - p0.X) * (a.X - p0.X) + (a.Y - p0.Y) * (a.Y - p0.Y);
                double db = (b.X - p0.X) * (b.X - p0.X) + (b.Y - p0.Y) * (b.Y - p0.Y);
                return da.CompareTo(db);
            }
            return c > 0 ? -1 : 1;
        });

        var stack = new List<(double X, double Y)> { p0 };
        foreach (var p in rest)
        {
            while (stack.Count >= 2 && Cross(stack[^2], stack[^1], p) <= 0) stack.RemoveAt(stack.Count - 1);
            stack.Add(p);
        }
        return new ConvexHullResult(stack.ToArray(), $"{Ns} n={points.Length}, hull={stack.Count}");
    }
}
