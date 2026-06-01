using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record DelaunayResult(
    (int A, int B, int C)[] Triangles,
    string Reason);

/// <summary>
/// Delaunay triangulation via the brute-force in-circle test: a
/// triple (a,b,c) of input points is a Delaunay triangle iff no
/// other input point lies strictly inside its circumcircle. The
/// in-circle predicate uses the standard 3x3 determinant. Cost is
/// O(n^4); intended for small point sets where the incremental-flip
/// algorithm would add machinery without altering the output.
/// </summary>
public static class DelaunayIncrementalFlip
{
    private const string Ns = "VL.cog.delaunay";

    private static double InCircle((double X, double Y) a, (double X, double Y) b, (double X, double Y) c, (double X, double Y) d)
    {
        double ax = a.X - d.X, ay = a.Y - d.Y;
        double bx = b.X - d.X, by = b.Y - d.Y;
        double cx = c.X - d.X, cy = c.Y - d.Y;
        double det = (ax * ax + ay * ay) * (bx * cy - by * cx)
                   - (bx * bx + by * by) * (ax * cy - ay * cx)
                   + (cx * cx + cy * cy) * (ax * by - ay * bx);
        return det;
    }

    private static double Orient((double X, double Y) a, (double X, double Y) b, (double X, double Y) c)
        => (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);

    public static DelaunayResult Compute((double X, double Y)[] points)
    {
        if (points is null) throw new ArgumentNullException(nameof(points));
        int n = points.Length;
        if (n < 3) throw new ArgumentException("At least 3 points required.", nameof(points));

        var tris = new List<(int, int, int)>();
        for (int i = 0; i < n; i++)
            for (int j = i + 1; j < n; j++)
                for (int k = j + 1; k < n; k++)
                {
                    double o = Orient(points[i], points[j], points[k]);
                    if (Math.Abs(o) < 1e-12) continue;
                    // Make CCW.
                    int a = i, b = j, c = k;
                    if (o < 0) (b, c) = (c, b);

                    bool isDelaunay = true;
                    for (int p = 0; p < n; p++)
                    {
                        if (p == a || p == b || p == c) continue;
                        if (InCircle(points[a], points[b], points[c], points[p]) > 1e-12) { isDelaunay = false; break; }
                    }
                    if (isDelaunay) tris.Add((a, b, c));
                }
        return new DelaunayResult(tris.ToArray(), $"{Ns} n={n}, tris={tris.Count}");
    }
}
