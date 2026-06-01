using System;
using System.Linq;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class ConvexHullScannerTests
{
    [Fact]
    public void Scan_Square_ReturnsFourCorners()
    {
        var pts = new[]
        {
            new Point2D(0, 0), new Point2D(1, 0), new Point2D(1, 1), new Point2D(0, 1),
            new Point2D(0.5, 0.5),
        };
        var r = ConvexHullScanner.Scan(pts);
        Assert.Equal(4, r.Hull.Count);
        Assert.False(r.Degenerate);
    }

    [Fact]
    public void Scan_CollinearPoints_AreDegenerate()
    {
        var pts = new[] { new Point2D(0, 0), new Point2D(1, 1), new Point2D(2, 2) };
        var r = ConvexHullScanner.Scan(pts);
        Assert.True(r.Degenerate);
    }

    [Fact]
    public void Scan_TwoPoints_AreDegenerate()
    {
        var r = ConvexHullScanner.Scan(new[] { new Point2D(0, 0), new Point2D(1, 1) });
        Assert.True(r.Degenerate);
        Assert.Equal(2, r.Hull.Count);
    }

    [Fact]
    public void Scan_TriangleWithInteriorPoint_HullIsTriangle()
    {
        var pts = new[]
        {
            new Point2D(0, 0), new Point2D(4, 0), new Point2D(2, 3), new Point2D(2, 1),
        };
        var r = ConvexHullScanner.Scan(pts);
        Assert.Equal(3, r.Hull.Count);
    }

    [Fact]
    public void Scan_DuplicatesIgnored()
    {
        var pts = new[]
        {
            new Point2D(0, 0), new Point2D(0, 0), new Point2D(2, 0), new Point2D(0, 2),
        };
        var r = ConvexHullScanner.Scan(pts);
        Assert.Equal(3, r.Hull.Count);
    }

    [Fact]
    public void Scan_HullIsCounterClockwise()
    {
        var pts = new[]
        {
            new Point2D(0, 0), new Point2D(2, 0), new Point2D(2, 2), new Point2D(0, 2),
        };
        var r = ConvexHullScanner.Scan(pts);
        // Signed area > 0 for CCW.
        double area = 0;
        for (int i = 0; i < r.Hull.Count; i++)
        {
            var p = r.Hull[i];
            var q = r.Hull[(i + 1) % r.Hull.Count];
            area += p.X * q.Y - q.X * p.Y;
        }
        Assert.True(area > 0);
    }

    [Fact]
    public void Scan_EmptyThrows()
    {
        Assert.Throws<ArgumentException>(() => ConvexHullScanner.Scan(Array.Empty<Point2D>()));
    }

    [Fact]
    public void Scan_NullThrows()
    {
        Assert.Throws<ArgumentNullException>(() => ConvexHullScanner.Scan(null!));
    }

    [Fact]
    public void Scan_ManyPoints_HullVerticesAreSubset()
    {
        var pts = Enumerable.Range(0, 50).Select(i => new Point2D(Math.Cos(i * 0.2), Math.Sin(i * 0.2))).ToArray();
        var r = ConvexHullScanner.Scan(pts);
        Assert.All(r.Hull, h => Assert.Contains(h, pts));
    }

    [Fact]
    public void Scan_NonFiniteThrows()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Point2D(double.NaN, 0));
    }
}
