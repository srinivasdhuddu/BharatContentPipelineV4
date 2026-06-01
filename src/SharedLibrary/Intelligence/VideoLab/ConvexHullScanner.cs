using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record Point2D
{
    public double X { get; }
    public double Y { get; }

    public Point2D(double x, double y)
    {
        if (!double.IsFinite(x)) throw new ArgumentOutOfRangeException(nameof(x), "X must be finite.");
        if (!double.IsFinite(y)) throw new ArgumentOutOfRangeException(nameof(y), "Y must be finite.");
        X = x;
        Y = y;
    }
}

public sealed record ConvexHullReport(
    IReadOnlyList<Point2D> Hull,
    int InputCount,
    bool Degenerate,
    string Reason);

/// <summary>
/// Andrew's monotone-chain convex hull. O(N log N). Counter-clockwise, no duplicate endpoint.
/// Cross product sign decides left turn (&gt; 0), right turn (&lt; 0), collinear (= 0).
/// </summary>
public static class ConvexHullScanner
{
    private const string Ns = "VL.cog.hull";

    public static ConvexHullReport Scan(IReadOnlyList<Point2D> points)
    {
        if (points is null) throw new ArgumentNullException(nameof(points));
        if (points.Count == 0) throw new ArgumentException("points must be non-empty.", nameof(points));

        var sorted = points
            .Distinct()
            .OrderBy(p => p.X)
            .ThenBy(p => p.Y)
            .ToList();

        if (sorted.Count <= 2)
        {
            return new ConvexHullReport(sorted, points.Count, Degenerate: true,
                $"{Ns}: degenerate hull (n={sorted.Count}).");
        }

        var lower = new List<Point2D>();
        foreach (var p in sorted)
        {
            while (lower.Count >= 2 && Cross(lower[^2], lower[^1], p) <= 0) lower.RemoveAt(lower.Count - 1);
            lower.Add(p);
        }

        var upper = new List<Point2D>();
        for (int i = sorted.Count - 1; i >= 0; i--)
        {
            var p = sorted[i];
            while (upper.Count >= 2 && Cross(upper[^2], upper[^1], p) <= 0) upper.RemoveAt(upper.Count - 1);
            upper.Add(p);
        }

        lower.RemoveAt(lower.Count - 1);
        upper.RemoveAt(upper.Count - 1);
        lower.AddRange(upper);

        bool degenerate = lower.Count < 3;
        return new ConvexHullReport(lower, points.Count, degenerate,
            $"{Ns}: hull |V|={lower.Count} from {points.Count} points{(degenerate ? " (degenerate)" : "")}.");
    }

    private static double Cross(Point2D o, Point2D a, Point2D b)
        => (a.X - o.X) * (b.Y - o.Y) - (a.Y - o.Y) * (b.X - o.X);
}
