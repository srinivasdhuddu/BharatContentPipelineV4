using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record AlphaShapeResult(
    int[][] Edges,
    int[][] Triangles,
    int VertexCount,
    string Reason);

/// <summary>
/// Alpha-shape filtration on a 2D point cloud. For radius alpha the
/// alpha-complex contains a simplex sigma iff there exists an empty open
/// ball of radius alpha that contains the vertices of sigma on its
/// boundary and no other point of the cloud in its interior. We enumerate
/// edges and triangles up to alpha by checking the empty-ball criterion
/// directly (O(n^4) brute force, suitable for small n / unit tests).
/// </summary>
public static class AlphaShapeFiltration
{
    private const string Ns = "VL.cog.alpha";

    public static AlphaShapeResult Build2D(double[,] points, double alpha)
    {
        if (points is null) throw new ArgumentNullException(nameof(points));
        if (points.GetLength(1) != 2) throw new ArgumentException("only 2D points supported.", nameof(points));
        int n = points.GetLength(0);
        if (n == 0) throw new ArgumentException("points must be non-empty.", nameof(points));
        if (!(alpha >= 0)) throw new ArgumentOutOfRangeException(nameof(alpha));

        bool BallEmpty(double cx, double cy, double r, int skipA, int skipB, int skipC)
        {
            for (int p = 0; p < n; p++)
            {
                if (p == skipA || p == skipB || p == skipC) continue;
                double dx = points[p, 0] - cx, dy = points[p, 1] - cy;
                if (dx * dx + dy * dy < r * r - 1e-12) return false;
            }
            return true;
        }

        // Edge (i,j): empty ball of radius alpha through both endpoints.
        // Centre lies on perpendicular bisector at distance sqrt(alpha^2 - (d/2)^2) from midpoint;
        // we just require the diameter ball of radius alpha exists, which is satisfied iff d/2 <= alpha,
        // and at least one centre choice (above or below the chord) has empty interior.
        var edges = new List<int[]>();
        for (int i = 0; i < n; i++)
            for (int j = i + 1; j < n; j++)
            {
                double dx = points[i, 0] - points[j, 0], dy = points[i, 1] - points[j, 1];
                double dist = Math.Sqrt(dx * dx + dy * dy);
                if (dist / 2 > alpha) continue;
                double mx = 0.5 * (points[i, 0] + points[j, 0]);
                double my = 0.5 * (points[i, 1] + points[j, 1]);
                double offset = Math.Sqrt(Math.Max(0, alpha * alpha - dist * dist / 4));
                // Perp unit:
                double nxn = -dy / (dist + 1e-300), nyn = dx / (dist + 1e-300);
                bool ok = BallEmpty(mx + offset * nxn, my + offset * nyn, alpha, i, j, -1)
                       || BallEmpty(mx - offset * nxn, my - offset * nyn, alpha, i, j, -1);
                if (ok) edges.Add(new[] { i, j });
            }

        // Triangle (i,j,k): circumcircle radius <= alpha and circumcircle empty.
        var triangles = new List<int[]>();
        for (int i = 0; i < n; i++)
            for (int j = i + 1; j < n; j++)
                for (int k = j + 1; k < n; k++)
                {
                    double ax = points[i, 0], ay = points[i, 1];
                    double bx = points[j, 0], by = points[j, 1];
                    double cx2 = points[k, 0], cy2 = points[k, 1];
                    double D = 2 * (ax * (by - cy2) + bx * (cy2 - ay) + cx2 * (ay - by));
                    if (Math.Abs(D) < 1e-15) continue;
                    double ux = ((ax * ax + ay * ay) * (by - cy2) + (bx * bx + by * by) * (cy2 - ay) + (cx2 * cx2 + cy2 * cy2) * (ay - by)) / D;
                    double uy = ((ax * ax + ay * ay) * (cx2 - bx) + (bx * bx + by * by) * (ax - cx2) + (cx2 * cx2 + cy2 * cy2) * (bx - ax)) / D;
                    double r = Math.Sqrt((ax - ux) * (ax - ux) + (ay - uy) * (ay - uy));
                    if (r > alpha) continue;
                    if (BallEmpty(ux, uy, r, i, j, k)) triangles.Add(new[] { i, j, k });
                }

        return new AlphaShapeResult(
            edges.ToArray(), triangles.ToArray(), n,
            $"{Ns} n={n}, alpha={alpha:G6}, |E|={edges.Count}, |T|={triangles.Count}");
    }
}
