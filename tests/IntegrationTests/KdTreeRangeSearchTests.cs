using SharedLibrary.Intelligence.VideoLab;
using Xunit;
using System;

namespace IntegrationTests;

public class KdTreeRangeSearchTests
{
    [Fact]
    public void Range_Returns_PointsInsideBox()
    {
        var pts = new (double, double)[] { (1, 1), (2, 5), (5, 5), (6, 6), (9, 1), (3, 4) };
        var r = KdTreeRangeSearch.Search(pts, xMin: 2, xMax: 6, yMin: 4, yMax: 6);
        Assert.Equal(new[] { 1, 2, 3, 5 }, r.Indices);
    }

    [Fact]
    public void Empty_Range_Returns_Empty()
    {
        var pts = new (double, double)[] { (1, 1), (2, 2) };
        var r = KdTreeRangeSearch.Search(pts, 100, 200, 100, 200);
        Assert.Empty(r.Indices);
    }

    [Fact]
    public void Validates_Input()
    {
        Assert.Throws<ArgumentException>(() => KdTreeRangeSearch.Search(new (double, double)[] { (0, 0) }, 5, 1, 0, 10));
    }
}
