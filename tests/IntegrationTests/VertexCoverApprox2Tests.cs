using System;
using System.Linq;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class VertexCoverApprox2Tests
{
    [Fact]
    public void Build_TriangleGraph_PicksTwoVertices()
    {
        // K3: edges (0,1),(1,2),(0,2). Optimal cover size 2. Approx must give size 2.
        var edges = new (int, int)[] { (0, 1), (1, 2), (0, 2) };
        var r = VertexCoverApprox2.Build(3, edges);
        Assert.Equal(2, r.Cover.Count);
        // Every edge must be covered.
        foreach (var (u, v) in edges)
            Assert.True(r.Cover.Contains(u) || r.Cover.Contains(v));
    }

    [Fact]
    public void Build_BoundHolds_AtMostTwiceMatching()
    {
        var edges = new (int, int)[] { (0, 1), (2, 3), (4, 5), (1, 2) };
        var r = VertexCoverApprox2.Build(6, edges);
        Assert.True(r.Cover.Count <= 2 * r.Matching.Count);
        foreach (var (u, v) in edges)
            Assert.True(r.Cover.Contains(u) || r.Cover.Contains(v), $"edge ({u},{v}) uncovered");
    }

    [Fact]
    public void Build_NoEdges_EmptyCover()
    {
        var r = VertexCoverApprox2.Build(5, Array.Empty<(int, int)>());
        Assert.Empty(r.Cover);
    }

    [Fact]
    public void Build_PathGraph_ReturnsValidCover()
    {
        // Path 0-1-2-3-4-5. Optimal cover = 3 (alternate vertices).
        var edges = new (int, int)[] { (0, 1), (1, 2), (2, 3), (3, 4), (4, 5) };
        var r = VertexCoverApprox2.Build(6, edges);
        // Algorithm should pick at most 2*3 = 6 vertices, and actually <= 4 here.
        Assert.True(r.Cover.Count <= 6);
        foreach (var (u, v) in edges)
            Assert.True(r.Cover.Contains(u) || r.Cover.Contains(v));
    }

    [Fact]
    public void Build_Validates_VertexBounds()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => VertexCoverApprox2.Build(2, new (int, int)[] { (0, 5) }));
        Assert.Throws<ArgumentOutOfRangeException>(() => VertexCoverApprox2.Build(0, Array.Empty<(int, int)>()));
    }
}
