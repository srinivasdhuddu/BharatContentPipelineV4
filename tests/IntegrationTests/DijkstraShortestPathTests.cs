using System;
using System.Collections.Generic;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class DijkstraShortestPathTests
{
    [Fact]
    public void Run_KnownGraph_ComputesCorrectDistances()
    {
        // Classic CLRS graph:
        // 0 -> 1 (10), 0 -> 4 (5), 1 -> 2 (1), 1 -> 4 (2),
        // 4 -> 1 (3), 4 -> 2 (9), 4 -> 3 (2), 2 -> 3 (4), 3 -> 0 (7), 3 -> 2 (6)
        var edges = new List<DijkstraEdge>
        {
            new(0,1,10), new(0,4,5),
            new(1,2,1), new(1,4,2),
            new(4,1,3), new(4,2,9), new(4,3,2),
            new(2,3,4),
            new(3,0,7), new(3,2,6)
        };
        var r = DijkstraShortestPath.Run(5, edges, source: 0);
        Assert.Equal(0.0, r.Distances[0], 9);
        Assert.Equal(8.0, r.Distances[1], 9);
        Assert.Equal(9.0, r.Distances[2], 9);
        Assert.Equal(7.0, r.Distances[3], 9);
        Assert.Equal(5.0, r.Distances[4], 9);
    }

    [Fact]
    public void Run_DisconnectedVertex_DistanceInfinity()
    {
        var edges = new List<DijkstraEdge> { new(0, 1, 1.0) };
        var r = DijkstraShortestPath.Run(3, edges, 0);
        Assert.Equal(0.0, r.Distances[0]);
        Assert.Equal(1.0, r.Distances[1]);
        Assert.True(double.IsPositiveInfinity(r.Distances[2]));
    }

    [Fact]
    public void Run_RejectsNegativeWeight()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new DijkstraEdge(0, 1, -1.0));
    }

    [Fact]
    public void Run_Validates_Inputs()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => DijkstraShortestPath.Run(0, new List<DijkstraEdge>(), 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => DijkstraShortestPath.Run(2, new List<DijkstraEdge>(), 5));
    }
}
