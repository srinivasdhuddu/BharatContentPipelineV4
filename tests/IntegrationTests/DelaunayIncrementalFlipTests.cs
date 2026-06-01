using SharedLibrary.Intelligence.VideoLab;
using Xunit;
using System;

namespace IntegrationTests;

public class DelaunayIncrementalFlipTests
{
    [Fact]
    public void Rectangle_Has_TwoTriangles()
    {
        // Non-cocircular four points so the Delaunay triangulation is unique.
        var pts = new (double, double)[] { (0, 0), (4, 0), (4, 3), (0, 1) };
        var r = DelaunayIncrementalFlip.Compute(pts);
        Assert.Equal(2, r.Triangles.Length);
    }

    [Fact]
    public void SinglePoint_Inside_Triangle_GivesThreeSubTriangles()
    {
        var pts = new (double, double)[] { (0, 0), (4, 0), (2, 4), (2, 1) };
        var r = DelaunayIncrementalFlip.Compute(pts);
        Assert.Equal(3, r.Triangles.Length);
    }

    [Fact]
    public void Validates_Input()
    {
        Assert.Throws<ArgumentException>(() => DelaunayIncrementalFlip.Compute(new (double, double)[] { (0, 0), (1, 1) }));
    }
}
