using SharedLibrary.Intelligence.VideoLab;
using Xunit;
using System;

namespace IntegrationTests;

public class AlphaShapeFiltrationTests
{
    [Fact]
    public void Build2D_Triangle_AlphaLargerThanCircumradius_HasTriangle()
    {
        // Equilateral-ish; circumradius modest.
        var pts = new double[3, 2] { { 0, 0 }, { 2, 0 }, { 1, 1.7 } };
        var r = AlphaShapeFiltration.Build2D(pts, alpha: 5.0);
        Assert.Single(r.Triangles);
        Assert.Equal(3, r.Edges.Length);
    }

    [Fact]
    public void Build2D_SmallAlpha_NoSimplices()
    {
        var pts = new double[3, 2] { { 0, 0 }, { 10, 0 }, { 5, 8 } };
        var r = AlphaShapeFiltration.Build2D(pts, alpha: 0.1);
        Assert.Empty(r.Edges);
        Assert.Empty(r.Triangles);
    }

    [Fact]
    public void Build2D_Validates_Inputs()
    {
        Assert.Throws<ArgumentNullException>(() => AlphaShapeFiltration.Build2D(null!, 1.0));
        Assert.Throws<ArgumentException>(() => AlphaShapeFiltration.Build2D(new double[1, 3], 1.0));
        Assert.Throws<ArgumentException>(() => AlphaShapeFiltration.Build2D(new double[0, 2], 1.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => AlphaShapeFiltration.Build2D(new double[1, 2], -1));
    }
}
