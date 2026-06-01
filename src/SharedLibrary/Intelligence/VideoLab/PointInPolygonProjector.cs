using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.VideoLab;

public enum PointPolygonPosition
{
    Outside,
    Inside,
    OnBoundary,
}

public sealed record PointInPolygonReport(
    PointPolygonPosition Position,
    int CrossingCount,
    string Reason);

/// <summary>
/// Ray-casting point-in-polygon: shoot a ray to +X, count edge crossings.
/// Odd count =&gt; inside (Jordan curve theorem). Boundary detected via collinearity + bounding-box.
/// </summary>
public static class PointInPolygonProjector
{
    private const string Ns = "VL.cog.pip";

    public static PointInPolygonReport Locate(IReadOnlyList<Point2D> polygon, Point2D query)
    {
        if (polygon is null) throw new ArgumentNullException(nameof(polygon));
        if (query is null) throw new ArgumentNullException(nameof(query));
        if (polygon.Count < 3) throw new ArgumentException("polygon must have at least 3 vertices.", nameof(polygon));

        int n = polygon.Count;
        int crossings = 0;

        for (int i = 0, j = n - 1; i < n; j = i++)
        {
            var a = polygon[j];
            var b = polygon[i];

            // Boundary check: query collinear with (a,b) and within bounding box.
            double cross = (b.X - a.X) * (query.Y - a.Y) - (b.Y - a.Y) * (query.X - a.X);
            if (cross == 0
                && query.X >= Math.Min(a.X, b.X) && query.X <= Math.Max(a.X, b.X)
                && query.Y >= Math.Min(a.Y, b.Y) && query.Y <= Math.Max(a.Y, b.Y))
            {
                return new PointInPolygonReport(PointPolygonPosition.OnBoundary, 0,
                    $"{Ns}: query lies on edge {j}-{i}.");
            }

            // Ray-cast: edge crosses horizontal ray from query to +infinity if its endpoints
            // straddle query.Y and the intersection X is to the right.
            bool yStraddles = (a.Y > query.Y) != (b.Y > query.Y);
            if (yStraddles)
            {
                double xIntersect = a.X + (query.Y - a.Y) * (b.X - a.X) / (b.Y - a.Y);
                if (xIntersect > query.X) crossings++;
            }
        }

        var pos = (crossings % 2 == 1) ? PointPolygonPosition.Inside : PointPolygonPosition.Outside;
        return new PointInPolygonReport(pos, crossings, $"{Ns}: crossings={crossings} -> {pos}.");
    }
}
