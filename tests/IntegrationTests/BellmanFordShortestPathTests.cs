using System;
using System.Collections.Generic;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class BellmanFordShortestPathTests
{
    [Fact]
    public void Run_HandlesNegativeEdgesNoCycle()
    {
        // 0 -> 1 (1), 1 -> 2 (-2), 0 -> 2 (4): shortest 0->2 is via 1 = -1.
        var edges = new List<BellmanFordEdge>
        {
            new(0,1,1), new(1,2,-2), new(0,2,4)
        };
        var r = BellmanFordShortestPath.Run(3, edges, 0);
        Assert.False(r.HasNegativeCycle);
        Assert.Equal(0.0, r.Distances[0], 9);
        Assert.Equal(1.0, r.Distances[1], 9);
        Assert.Equal(-1.0, r.Distances[2], 9);
    }

    [Fact]
    public void Run_DetectsNegativeCycle()
    {
        // 0 -> 1 (1), 1 -> 2 (-1), 2 -> 1 (-1)  forms a negative cycle 1<->2.
        var edges = new List<BellmanFordEdge>
        {
            new(0,1,1), new(1,2,-1), new(2,1,-1)
        };
        var r = BellmanFordShortestPath.Run(3, edges, 0);
        Assert.True(r.HasNegativeCycle);
        Assert.True(double.IsNegativeInfinity(r.Distances[1]) || double.IsNegativeInfinity(r.Distances[2]));
    }

    [Fact]
    public void Run_AgreesWithDijkstra_OnNonNegativeGraph()
    {
        var dEdges = new List<DijkstraEdge>
        {
            new(0,1,10), new(0,4,5),
            new(1,2,1), new(1,4,2),
            new(4,1,3), new(4,2,9), new(4,3,2),
            new(2,3,4),
            new(3,0,7), new(3,2,6)
        };
        var bfEdges = new List<BellmanFordEdge>();
        foreach (var e in dEdges) bfEdges.Add(new BellmanFordEdge(e.From, e.To, e.Weight));

        var d = DijkstraShortestPath.Run(5, dEdges, 0);
        var b = BellmanFordShortestPath.Run(5, bfEdges, 0);
        for (int i = 0; i < 5; i++)
            Assert.Equal(d.Distances[i], b.Distances[i], 9);
    }

    [Fact]
    public void Run_Validates_Inputs()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => BellmanFordShortestPath.Run(0, new List<BellmanFordEdge>(), 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => BellmanFordShortestPath.Run(2, new List<BellmanFordEdge>(), 5));
    }
}
