using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record DelaunayTriangle(int A, int B, int C);

public sealed record DelaunayTriangulation(
    IReadOnlyList<DelaunayTriangle> Triangles,
    int PointCount,
    string Reason);

/// <summary>
/// Bowyer-Watson incremental Delaunay triangulation in 2D.
/// For each inserted point p, remove every triangle whose circumcircle
/// contains p (the "bad" set), then re-triangulate the resulting cavity
/// by connecting p to each boundary edge.
/// </summary>
public static class DelaunayTriangulationBowyerWatson
{
    private const string Ns = "VL.cog.delaunay";

    public static DelaunayTriangulation Triangulate(IReadOnlyList<Point2D> points)
    {
        if (points is null) throw new ArgumentNullException(nameof(points));
        if (points.Count < 3)
            throw new ArgumentException("at least 3 points required.", nameof(points));

        int n = points.Count;
        double minX = points.Min(p => p.X), minY = points.Min(p => p.Y);
        double maxX = points.Max(p => p.X), maxY = points.Max(p => p.Y);
        double dx = maxX - minX, dy = maxY - minY;
        double dMax = Math.Max(dx, dy);
        if (dMax == 0)
            throw new ArgumentException("points are coincident.", nameof(points));
        double midX = (minX + maxX) / 2, midY = (minY + maxY) / 2;

        var pts = new Point2D[n + 3];
        for (int i = 0; i < n; i++) pts[i] = points[i];
        pts[n] = new Point2D(midX - 20 * dMax, midY - dMax);
        pts[n + 1] = new Point2D(midX, midY + 20 * dMax);
        pts[n + 2] = new Point2D(midX + 20 * dMax, midY - dMax);

        var triangles = new List<(int a, int b, int c)> { (n, n + 1, n + 2) };

        for (int i = 0; i < n; i++)
        {
            var bad = new List<int>();
            for (int t = 0; t < triangles.Count; t++)
                if (InCircumcircle(pts, triangles[t], pts[i])) bad.Add(t);

            var edges = new List<(int u, int v)>();
            foreach (var ti in bad)
            {
                var (a, b, c) = triangles[ti];
                edges.Add((a, b));
                edges.Add((b, c));
                edges.Add((c, a));
            }

            // Boundary = edges that occur exactly once across the bad set.
            var boundary = new List<(int u, int v)>();
            for (int e = 0; e < edges.Count; e++)
            {
                bool shared = false;
                for (int f = 0; f < edges.Count; f++)
                {
                    if (e == f) continue;
                    var (eu, ev) = edges[e];
                    var (fu, fv) = edges[f];
                    if ((eu == fu && ev == fv) || (eu == fv && ev == fu))
                    { shared = true; break; }
                }
                if (!shared) boundary.Add(edges[e]);
            }

            bad.Sort();
            for (int k = bad.Count - 1; k >= 0; k--) triangles.RemoveAt(bad[k]);
            foreach (var (u, v) in boundary) triangles.Add((u, v, i));
        }

        // Drop any triangle still touching the super-triangle (indices >= n).
        var result = new List<DelaunayTriangle>();
        foreach (var (a, b, c) in triangles)
            if (a < n && b < n && c < n)
                result.Add(new DelaunayTriangle(a, b, c));

        return new DelaunayTriangulation(result, n,
            $"{Ns} Bowyer-Watson; n={n}, triangles={result.Count}");
    }

    /// <summary>
    /// Robust in-circumcircle test via a 3x3 determinant of lifted coordinates.
    /// Sign depends on triangle orientation; we orient first.
    /// </summary>
    private static bool InCircumcircle(Point2D[] pts, (int a, int b, int c) t, Point2D p)
    {
        var pa = pts[t.a]; var pb = pts[t.b]; var pc = pts[t.c];
        double ax = pa.X - p.X, ay = pa.Y - p.Y;
        double bx = pb.X - p.X, by = pb.Y - p.Y;
        double cx = pc.X - p.X, cy = pc.Y - p.Y;
        double det =
            (ax * ax + ay * ay) * (bx * cy - cx * by) -
            (bx * bx + by * by) * (ax * cy - cx * ay) +
            (cx * cx + cy * cy) * (ax * by - bx * ay);
        double orient = (pb.X - pa.X) * (pc.Y - pa.Y) - (pb.Y - pa.Y) * (pc.X - pa.X);
        return orient > 0 ? det > 0 : det < 0;
    }
}
