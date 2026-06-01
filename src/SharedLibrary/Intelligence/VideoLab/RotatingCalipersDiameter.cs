using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record DiameterResult(Point2D A, Point2D B, double Distance, string Reason);

/// <summary>
/// Diameter of a 2D point set via rotating calipers on the convex hull
/// (Shamos 1978). The diameter is realised by an antipodal pair of hull
/// vertices; we walk the hull keeping an antipodal index that maximises
/// 2 * area(edge_i, vertex_j) ~ perpendicular distance from j to edge_i.
/// O(n log n) for the hull plus O(h) for the calipers walk.
/// </summary>
public static class RotatingCalipersDiameter
{
    private const string Ns = "VL.cog.calipers";

    public static DiameterResult Compute(IReadOnlyList<Point2D> points)
    {
        if (points is null) throw new ArgumentNullException(nameof(points));
        if (points.Count == 0)
            throw new ArgumentException("non-empty required.", nameof(points));
        if (points.Count == 1)
            return new DiameterResult(points[0], points[0], 0,
                $"{Ns} singleton");

        var hull = ConvexHullScanner.Scan(points).Hull;
        int m = hull.Count;

        if (m <= 2)
        {
            double bd = 0; Point2D ba = hull[0], bb = hull[0];
            for (int i = 0; i < m; i++)
                for (int j = i + 1; j < m; j++)
                {
                    double d = Dist(hull[i], hull[j]);
                    if (d > bd) { bd = d; ba = hull[i]; bb = hull[j]; }
                }
            return new DiameterResult(ba, bb, bd,
                $"{Ns} degenerate hull m={m}, d={bd:F6}");
        }

        int jp = 1;
        double maxD = 0;
        Point2D pa = hull[0], pb = hull[0];
        for (int i = 0; i < m; i++)
        {
            int iNext = (i + 1) % m;
            while (Cross2x(hull[i], hull[iNext], hull[(jp + 1) % m]) >
                   Cross2x(hull[i], hull[iNext], hull[jp]))
                jp = (jp + 1) % m;

            double d1 = Dist(hull[i], hull[jp]);
            if (d1 > maxD) { maxD = d1; pa = hull[i]; pb = hull[jp]; }
            double d2 = Dist(hull[iNext], hull[jp]);
            if (d2 > maxD) { maxD = d2; pa = hull[iNext]; pb = hull[jp]; }
        }
        return new DiameterResult(pa, pb, maxD,
            $"{Ns} rotating calipers; n={points.Count}, hull={m}, d={maxD:F6}");
    }

    private static double Dist(Point2D a, Point2D b)
    {
        double dx = a.X - b.X, dy = a.Y - b.Y;
        return Math.Sqrt(dx * dx + dy * dy);
    }

    /// <summary>|2 * signed area of triangle (o,a,b)| — proportional to the
    /// perpendicular distance from b to the line oa.</summary>
    private static double Cross2x(Point2D o, Point2D a, Point2D b)
    {
        return Math.Abs((a.X - o.X) * (b.Y - o.Y) - (a.Y - o.Y) * (b.X - o.X));
    }
}
