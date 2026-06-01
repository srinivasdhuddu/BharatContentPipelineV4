using SharedLibrary.Intelligence.VideoLab;
using Xunit;
using System;

namespace IntegrationTests;

public class ConvexHullGrahamScanTests
{
    [Fact]
    public void Square_With_InteriorPoint()
    {
        var pts = new (double, double)[] { (0, 0), (1, 0), (1, 1), (0, 1), (0.5, 0.5) };
        var r = ConvexHullGrahamScan.Compute(pts);
        Assert.Equal(4, r.Hull.Length);
    }

    [Fact]
    public void Triangle_AllOnHull()
    {
        var pts = new (double, double)[] { (0, 0), (4, 0), (2, 3) };
        var r = ConvexHullGrahamScan.Compute(pts);
        Assert.Equal(3, r.Hull.Length);
    }

    [Fact]
    public void Validates_Input()
    {
        Assert.Throws<ArgumentException>(() => ConvexHullGrahamScan.Compute(new (double, double)[] { (0, 0), (1, 1) }));
    }
}
