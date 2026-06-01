using System;
using System.Collections.Generic;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class KruskalMinimumSpanningTreeTests
{
    [Fact]
    public void Run_KnownGraph_ComputesMstWeight()
    {
        // Classic CLRS undirected graph (4 vertices):
        //  0-1 (1), 0-2 (4), 1-2 (2), 1-3 (5), 2-3 (3)
        // MST: 0-1, 1-2, 2-3 -> total weight 6.
        var edges = new List<KruskalEdge>
        {
            new(0,1,1), new(0,2,4), new(1,2,2), new(1,3,5), new(2,3,3)
        };
        var r = KruskalMinimumSpanningTree.Run(4, edges);
        Assert.True(r.IsSpanning);
        Assert.Equal(3, r.MstEdges.Count);
        Assert.Equal(6.0, r.TotalWeight, 9);
        Assert.Equal(1, r.Components);
    }

    [Fact]
    public void Run_DisconnectedGraph_ReturnsForest()
    {
        // {0,1} component and {2,3} component, no edge between.
        var edges = new List<KruskalEdge> { new(0, 1, 2.0), new(2, 3, 3.0) };
        var r = KruskalMinimumSpanningTree.Run(4, edges);
        Assert.False(r.IsSpanning);
        Assert.Equal(2, r.Components);
        Assert.Equal(2, r.MstEdges.Count);
        Assert.Equal(5.0, r.TotalWeight, 9);
    }

    [Fact]
    public void Run_SkipsSelfLoopsAndDuplicateEdges()
    {
        var edges = new List<KruskalEdge>
        {
            new(0,0,0), new(0,1,5), new(0,1,1), new(1,2,2)
        };
        var r = KruskalMinimumSpanningTree.Run(3, edges);
        Assert.Equal(2, r.MstEdges.Count);
        Assert.Equal(3.0, r.TotalWeight, 9);
        Assert.True(r.IsSpanning);
    }

    [Fact]
    public void Run_Validates_Inputs()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => KruskalMinimumSpanningTree.Run(0, new List<KruskalEdge>()));
        Assert.Throws<ArgumentOutOfRangeException>(() => new KruskalEdge(-1, 0, 1));
    }
}
