using System;
using System.Collections.Generic;
using System.Linq;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class DelaunayTriangulationBowyerWatsonTests
{
    [Fact]
    public void Triangulate_Square_ProducesTwoTriangles_CoveringAllPoints()
    {
        var pts = new List<Point2D>
        {
            new(0, 0), new(1, 0), new(1, 1), new(0, 1)
        };
        var t = DelaunayTriangulationBowyerWatson.Triangulate(pts);
        Assert.Equal(4, t.PointCount);
        Assert.Equal(2, t.Triangles.Count);
        // All four input indices must appear at least once across triangles.
        var used = new HashSet<int>();
        foreach (var tri in t.Triangles) { used.Add(tri.A); used.Add(tri.B); used.Add(tri.C); }
        Assert.True(used.SetEquals(new[] { 0, 1, 2, 3 }));
        Assert.Contains("delaunay", t.Reason);
    }

    [Fact]
    public void Triangulate_RandomPoints_DelaunayConditionHolds()
    {
        var rng = new Random(42);
        var pts = Enumerable.Range(0, 25)
            .Select(_ => new Point2D(rng.NextDouble() * 100, rng.NextDouble() * 100))
            .ToList();
        var t = DelaunayTriangulationBowyerWatson.Triangulate(pts);
        Assert.True(t.Triangles.Count > 0);

        // Empty-circumcircle property: no point lies strictly inside any triangle's circumcircle.
        foreach (var tri in t.Triangles)
        {
            var pa = pts[tri.A]; var pb = pts[tri.B]; var pc = pts[tri.C];
            for (int k = 0; k < pts.Count; k++)
            {
                if (k == tri.A || k == tri.B || k == tri.C) continue;
                Assert.False(StrictlyInside(pa, pb, pc, pts[k]),
                    $"point {k} inside circumcircle of tri ({tri.A},{tri.B},{tri.C})");
            }
        }
    }

    [Fact]
    public void Triangulate_Validates_Inputs()
    {
        Assert.Throws<ArgumentNullException>(() => DelaunayTriangulationBowyerWatson.Triangulate(null!));
        Assert.Throws<ArgumentException>(() =>
            DelaunayTriangulationBowyerWatson.Triangulate(new List<Point2D> { new(0, 0), new(1, 0) }));
        Assert.Throws<ArgumentException>(() =>
            DelaunayTriangulationBowyerWatson.Triangulate(new List<Point2D> { new(1, 1), new(1, 1), new(1, 1) }));
    }

    private static bool StrictlyInside(Point2D a, Point2D b, Point2D c, Point2D p)
    {
        double ax = a.X - p.X, ay = a.Y - p.Y;
        double bx = b.X - p.X, by = b.Y - p.Y;
        double cx = c.X - p.X, cy = c.Y - p.Y;
        double det =
            (ax * ax + ay * ay) * (bx * cy - cx * by) -
            (bx * bx + by * by) * (ax * cy - cx * ay) +
            (cx * cx + cy * cy) * (ax * by - bx * ay);
        double orient = (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
        // strictly inside (with tolerance) when sign(det) == sign(orient) and |det| > eps
        const double eps = 1e-7;
        return orient > 0 ? det > eps : det < -eps;
    }
}
