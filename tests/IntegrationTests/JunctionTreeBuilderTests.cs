using System;
using System.Collections.Generic;
using System.Linq;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class JunctionTreeBuilderTests
{
    [Fact]
    public void Build_TriangulatedSquare_ProducesTwoTrianglesAndASeparator()
    {
        // 4-cycle with one chord: 0-1, 1-2, 2-3, 3-0, 0-2. Already triangulated.
        var edges = new (int, int)[] { (0, 1), (1, 2), (2, 3), (3, 0), (0, 2) };
        var order = new[] { 1, 3, 0, 2 };
        var r = JunctionTreeBuilder.Build(4, edges, order);
        Assert.Empty(r.FillIns); // already triangulated
        Assert.Equal(2, r.Cliques.Count);
        // Both triangles share separator {0,2}.
        Assert.Single(r.Edges);
        Assert.Equal(new[] { 0, 2 }, r.Edges[0].Separator);
    }

    [Fact]
    public void Build_4Cycle_AddsFillInToTriangulate()
    {
        // 0-1-2-3-0 with no chord. Eliminating 0 first connects 1 and 3.
        var edges = new (int, int)[] { (0, 1), (1, 2), (2, 3), (3, 0) };
        var order = new[] { 0, 2, 1, 3 };
        var r = JunctionTreeBuilder.Build(4, edges, order);
        Assert.NotEmpty(r.FillIns);
    }

    [Fact]
    public void Build_RunningIntersection_PathTreeOnChain()
    {
        // Chain: 0-1-2-3.
        var edges = new (int, int)[] { (0, 1), (1, 2), (2, 3) };
        var order = new[] { 0, 1, 2, 3 };
        var r = JunctionTreeBuilder.Build(4, edges, order);
        // Cliques are the 3 edges; tree has 2 separators.
        Assert.Equal(3, r.Cliques.Count);
        Assert.Equal(2, r.Edges.Count);
        // Every separator has size 1.
        Assert.All(r.Edges, e => Assert.Single(e.Separator));
    }

    [Fact]
    public void Build_ValidatesEliminationOrder_MissingNode()
    {
        var edges = new (int, int)[] { (0, 1) };
        Assert.Throws<ArgumentException>(() => JunctionTreeBuilder.Build(3, edges, new[] { 0, 1 }));
    }

    [Fact]
    public void Build_ValidatesEliminationOrder_Duplicate()
    {
        var edges = new (int, int)[] { (0, 1) };
        Assert.Throws<ArgumentException>(() => JunctionTreeBuilder.Build(2, edges, new[] { 0, 0 }));
    }

    [Fact]
    public void Build_SingletonGraph_ProducesOneCliqueNoEdges()
    {
        var r = JunctionTreeBuilder.Build(1, Array.Empty<(int, int)>(), new[] { 0 });
        Assert.Single(r.Cliques);
        Assert.Equal(new[] { 0 }, r.Cliques[0]);
        Assert.Empty(r.Edges);
    }
}
