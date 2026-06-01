using System;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record Segment2D
{
    public Point2D A { get; }
    public Point2D B { get; }

    public Segment2D(Point2D a, Point2D b)
    {
        A = a ?? throw new ArgumentNullException(nameof(a));
        B = b ?? throw new ArgumentNullException(nameof(b));
    }
}

public sealed record IntersectReport(
    bool Intersects,
    bool Collinear,
    string Reason);

/// <summary>
/// Robust 2-D segment intersection via CCW orientation tests.
/// orient(p,q,r) = sign((q-p) x (r-p)). Two segments intersect iff
/// orientations differ across each segment, with collinear-bound overlap handled separately.
/// </summary>
public static class SegmentIntersector
{
    private const string Ns = "VL.cog.segint";

    public static IntersectReport Test(Segment2D s, Segment2D t)
    {
        if (s is null) throw new ArgumentNullException(nameof(s));
        if (t is null) throw new ArgumentNullException(nameof(t));

        int o1 = Orient(s.A, s.B, t.A);
        int o2 = Orient(s.A, s.B, t.B);
        int o3 = Orient(t.A, t.B, s.A);
        int o4 = Orient(t.A, t.B, s.B);

        if (o1 != o2 && o3 != o4)
            return new IntersectReport(true, false, $"{Ns}: proper crossing.");

        // Collinear cases (all orientations zero).
        if (o1 == 0 && OnSegment(s.A, t.A, s.B)) return new IntersectReport(true, true, $"{Ns}: collinear t.A on s.");
        if (o2 == 0 && OnSegment(s.A, t.B, s.B)) return new IntersectReport(true, true, $"{Ns}: collinear t.B on s.");
        if (o3 == 0 && OnSegment(t.A, s.A, t.B)) return new IntersectReport(true, true, $"{Ns}: collinear s.A on t.");
        if (o4 == 0 && OnSegment(t.A, s.B, t.B)) return new IntersectReport(true, true, $"{Ns}: collinear s.B on t.");

        return new IntersectReport(false, false, $"{Ns}: disjoint.");
    }

    private static int Orient(Point2D p, Point2D q, Point2D r)
    {
        double v = (q.X - p.X) * (r.Y - p.Y) - (q.Y - p.Y) * (r.X - p.X);
        return v > 0 ? 1 : (v < 0 ? -1 : 0);
    }

    private static bool OnSegment(Point2D a, Point2D p, Point2D b)
        => p.X >= Math.Min(a.X, b.X) && p.X <= Math.Max(a.X, b.X)
        && p.Y >= Math.Min(a.Y, b.Y) && p.Y <= Math.Max(a.Y, b.Y);
}
