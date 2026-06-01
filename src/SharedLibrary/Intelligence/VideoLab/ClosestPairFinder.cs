using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record ClosestPairReport(
    Point2D A,
    Point2D B,
    double Distance,
    string Reason);

/// <summary>
/// Closest pair of points by divide-and-conquer in O(N log N).
/// Recursively split by X-median, recurse on halves, then check the strip
/// of width 2*delta around the dividing X, sorted by Y; only the next 7 points
/// need to be examined per query (Shamos-Hoey).
/// </summary>
public static class ClosestPairFinder
{
    private const string Ns = "VL.cog.closestpair";

    public static ClosestPairReport Find(IReadOnlyList<Point2D> points)
    {
        if (points is null) throw new ArgumentNullException(nameof(points));
        if (points.Count < 2) throw new ArgumentException("Need at least 2 points.", nameof(points));

        var byX = points.OrderBy(p => p.X).ThenBy(p => p.Y).ToArray();
        var (a, b, d) = Recurse(byX, 0, byX.Length - 1);
        return new ClosestPairReport(a, b, d, $"{Ns}: |P|={points.Count}, d={d:R}.");
    }

    private static (Point2D, Point2D, double) Recurse(Point2D[] px, int lo, int hi)
    {
        int n = hi - lo + 1;
        if (n <= 3) return Brute(px, lo, hi);

        int mid = (lo + hi) / 2;
        double midX = px[mid].X;

        var (laL, lbL, dL) = Recurse(px, lo, mid);
        var (laR, lbR, dR) = Recurse(px, mid + 1, hi);

        Point2D bestA, bestB;
        double best;
        if (dL <= dR) { bestA = laL; bestB = lbL; best = dL; }
        else { bestA = laR; bestB = lbR; best = dR; }

        // Strip: points with |x - midX| < best, sorted by Y.
        var strip = new List<Point2D>();
        for (int i = lo; i <= hi; i++)
        {
            if (Math.Abs(px[i].X - midX) < best) strip.Add(px[i]);
        }
        strip.Sort((p, q) => p.Y.CompareTo(q.Y));

        for (int i = 0; i < strip.Count; i++)
        {
            for (int j = i + 1; j < strip.Count && (strip[j].Y - strip[i].Y) < best; j++)
            {
                double d = Dist(strip[i], strip[j]);
                if (d < best) { best = d; bestA = strip[i]; bestB = strip[j]; }
            }
        }

        return (bestA, bestB, best);
    }

    private static (Point2D, Point2D, double) Brute(Point2D[] px, int lo, int hi)
    {
        Point2D a = px[lo], b = px[lo + 1];
        double best = Dist(a, b);
        for (int i = lo; i <= hi; i++)
        {
            for (int j = i + 1; j <= hi; j++)
            {
                double d = Dist(px[i], px[j]);
                if (d < best) { best = d; a = px[i]; b = px[j]; }
            }
        }
        return (a, b, best);
    }

    private static double Dist(Point2D p, Point2D q)
    {
        double dx = p.X - q.X, dy = p.Y - q.Y;
        return Math.Sqrt(dx * dx + dy * dy);
    }
}
