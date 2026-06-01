using System;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class PointInPolygonProjectorTests
{
    private static readonly Point2D[] UnitSquare =
    {
        new Point2D(0, 0), new Point2D(2, 0), new Point2D(2, 2), new Point2D(0, 2),
    };

    [Fact]
    public void Locate_Inside_ReturnsInside()
    {
        var r = PointInPolygonProjector.Locate(UnitSquare, new Point2D(1, 1));
        Assert.Equal(PointPolygonPosition.Inside, r.Position);
    }

    [Fact]
    public void Locate_Outside_ReturnsOutside()
    {
        var r = PointInPolygonProjector.Locate(UnitSquare, new Point2D(3, 3));
        Assert.Equal(PointPolygonPosition.Outside, r.Position);
    }

    [Fact]
    public void Locate_OnEdge_ReturnsBoundary()
    {
        var r = PointInPolygonProjector.Locate(UnitSquare, new Point2D(1, 0));
        Assert.Equal(PointPolygonPosition.OnBoundary, r.Position);
    }

    [Fact]
    public void Locate_OnVertex_ReturnsBoundary()
    {
        var r = PointInPolygonProjector.Locate(UnitSquare, new Point2D(0, 0));
        Assert.Equal(PointPolygonPosition.OnBoundary, r.Position);
    }

    [Fact]
    public void Locate_ConcavePolygon_PocketIsOutside()
    {
        // L-shape: (0,0)(4,0)(4,2)(2,2)(2,4)(0,4)
        var poly = new[]
        {
            new Point2D(0, 0), new Point2D(4, 0), new Point2D(4, 2),
            new Point2D(2, 2), new Point2D(2, 4), new Point2D(0, 4),
        };
        Assert.Equal(PointPolygonPosition.Outside,
            PointInPolygonProjector.Locate(poly, new Point2D(3, 3)).Position);
        Assert.Equal(PointPolygonPosition.Inside,
            PointInPolygonProjector.Locate(poly, new Point2D(1, 1)).Position);
    }

    [Fact]
    public void Locate_FarLeft_Outside()
    {
        var r = PointInPolygonProjector.Locate(UnitSquare, new Point2D(-5, 1));
        Assert.Equal(PointPolygonPosition.Outside, r.Position);
    }

    [Fact]
    public void Locate_TooFewVertices_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            PointInPolygonProjector.Locate(new[] { new Point2D(0, 0), new Point2D(1, 1) }, new Point2D(0, 0)));
    }

    [Fact]
    public void Locate_NullPolygon_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => PointInPolygonProjector.Locate(null!, new Point2D(0, 0)));
    }

    [Fact]
    public void Locate_NullQuery_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => PointInPolygonProjector.Locate(UnitSquare, null!));
    }

    [Fact]
    public void Locate_Triangle_Centroid_Inside()
    {
        var tri = new[] { new Point2D(0, 0), new Point2D(6, 0), new Point2D(3, 6) };
        var r = PointInPolygonProjector.Locate(tri, new Point2D(3, 2));
        Assert.Equal(PointPolygonPosition.Inside, r.Position);
    }
}
