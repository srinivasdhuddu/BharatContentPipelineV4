using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record EnclosingCircle(double Cx, double Cy, double Radius, string Reason);

/// <summary>
/// Welzl's minimum enclosing circle algorithm (1991), expected O(n) after a
/// random shuffle. Recursively maintains at most 3 boundary points; the
/// trivial circle through 0/1/2/3 boundary points is computed in closed form.
/// Determinism: shuffle uses a fixed seed.
/// </summary>
public static class MinimumEnclosingCircleWelzl
{
    private const string Ns = "VL.cog.welzl";

    public static EnclosingCircle Compute(IReadOnlyList<Point2D> points)
    {
        if (points is null) throw new ArgumentNullException(nameof(points));
        if (points.Count == 0)
            throw new ArgumentException("non-empty required.", nameof(points));

        var pts = new Point2D[points.Count];
        for (int i = 0; i < points.Count; i++) pts[i] = points[i];

        var rng = new Random(1);
        for (int i = pts.Length - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (pts[i], pts[j]) = (pts[j], pts[i]);
        }

        var c = WelzlRec(pts, pts.Length, new Point2D[3], 0);
        return new EnclosingCircle(c.cx, c.cy, c.r,
            $"{Ns} Welzl MEC; n={points.Count}, r={c.r:F6}");
    }

    private static (double cx, double cy, double r) WelzlRec(
        Point2D[] pts, int n, Point2D[] boundary, int b)
    {
        if (n == 0 || b == 3) return TrivialCircle(boundary, b);
        var p = pts[n - 1];
        var c = WelzlRec(pts, n - 1, boundary, b);
        if (Inside(c, p)) return c;
        boundary[b] = p;
        return WelzlRec(pts, n - 1, boundary, b + 1);
    }

    private static bool Inside((double cx, double cy, double r) c, Point2D p)
    {
        double dx = p.X - c.cx, dy = p.Y - c.cy;
        return dx * dx + dy * dy <= c.r * c.r + 1e-10;
    }

    private static (double cx, double cy, double r) TrivialCircle(Point2D[] b, int n)
    {
        if (n == 0) return (0, 0, 0);
        if (n == 1) return (b[0].X, b[0].Y, 0);
        if (n == 2)
        {
            double cx = (b[0].X + b[1].X) / 2;
            double cy = (b[0].Y + b[1].Y) / 2;
            double dx = b[0].X - cx, dy = b[0].Y - cy;
            return (cx, cy, Math.Sqrt(dx * dx + dy * dy));
        }
        return Circumcircle(b[0], b[1], b[2]);
    }

    private static (double cx, double cy, double r) Circumcircle(Point2D a, Point2D b, Point2D c)
    {
        double ax = a.X, ay = a.Y, bx = b.X, by = b.Y, cx = c.X, cy = c.Y;
        double d = 2 * (ax * (by - cy) + bx * (cy - ay) + cx * (ay - by));
        if (Math.Abs(d) < 1e-15) return (ax, ay, 0);
        double sa = ax * ax + ay * ay;
        double sb = bx * bx + by * by;
        double sc = cx * cx + cy * cy;
        double ux = (sa * (by - cy) + sb * (cy - ay) + sc * (ay - by)) / d;
        double uy = (sa * (cx - bx) + sb * (ax - cx) + sc * (bx - ax)) / d;
        double rx = ax - ux, ry = ay - uy;
        return (ux, uy, Math.Sqrt(rx * rx + ry * ry));
    }
}
