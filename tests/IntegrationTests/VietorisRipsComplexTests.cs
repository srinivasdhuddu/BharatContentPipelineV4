using SharedLibrary.Intelligence.VideoLab;
using Xunit;
using System;

namespace IntegrationTests;

public class VietorisRipsComplexTests
{
    [Fact]
    public void Build_TightCluster_AllPairsEdges()
    {
        // 3 close points, eps large -> all 3 edges + 1 triangle.
        var pts = new double[3, 2] { { 0, 0 }, { 1, 0 }, { 0, 1 } };
        var r = VietorisRipsComplex.Build(pts, epsilon: 2.0);
        Assert.Equal(3, r.Edges.Length);
        Assert.Single(r.Triangles);
    }

    [Fact]
    public void Build_SmallEpsilon_NoEdges()
    {
        var pts = new double[3, 2] { { 0, 0 }, { 10, 0 }, { 0, 10 } };
        var r = VietorisRipsComplex.Build(pts, epsilon: 1.0);
        Assert.Empty(r.Edges);
        Assert.Empty(r.Triangles);
    }

    [Fact]
    public void Build_PartialConnectivity_NoTriangle()
    {
        // Path 0-1-2 at distance 1; 0-2 distance 2 > eps=1.5 -> 2 edges, no triangle.
        var pts = new double[3, 2] { { 0, 0 }, { 1, 0 }, { 2, 0 } };
        var r = VietorisRipsComplex.Build(pts, epsilon: 1.5);
        Assert.Equal(2, r.Edges.Length);
        Assert.Empty(r.Triangles);
    }

    [Fact]
    public void Build_Validates_Inputs()
    {
        Assert.Throws<ArgumentNullException>(() => VietorisRipsComplex.Build(null!, 1.0));
        Assert.Throws<ArgumentException>(() => VietorisRipsComplex.Build(new double[0, 2], 1.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => VietorisRipsComplex.Build(new double[1, 2], -1));
    }
}
