using System;
using System.Collections.Generic;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class PageRankProjectorTests
{
    [Fact]
    public void Run_RanksSumToOne()
    {
        var edges = new List<(int, int)> { (0, 1), (1, 2), (2, 0), (2, 3) };
        var r = PageRankProjector.Run(4, edges);
        double sum = 0; foreach (var v in r.Ranks) sum += v;
        Assert.Equal(1.0, sum, 6);
        Assert.True(r.Converged);
    }

    [Fact]
    public void Run_HubVertexHasHigherRank()
    {
        // Star graph: 1,2,3 all point at 0.
        var edges = new List<(int, int)> { (1, 0), (2, 0), (3, 0) };
        var r = PageRankProjector.Run(4, edges);
        Assert.True(r.Ranks[0] > r.Ranks[1]);
        Assert.True(r.Ranks[0] > r.Ranks[2]);
        Assert.True(r.Ranks[0] > r.Ranks[3]);
    }

    [Fact]
    public void Run_DanglingNode_TeleportPreservesMass()
    {
        // 0 -> 1, 1 has no out-edges.  Without dangling fix, mass would leak.
        var edges = new List<(int, int)> { (0, 1) };
        var r = PageRankProjector.Run(2, edges);
        double sum = r.Ranks[0] + r.Ranks[1];
        Assert.Equal(1.0, sum, 6);
    }

    [Fact]
    public void Run_SymmetricGraph_UniformRanks()
    {
        // Bidirectional ring 0-1-2-0 -> all ranks equal by symmetry.
        var edges = new List<(int, int)> { (0, 1), (1, 0), (1, 2), (2, 1), (2, 0), (0, 2) };
        var r = PageRankProjector.Run(3, edges, tolerance: 1e-10);
        Assert.Equal(1.0 / 3.0, r.Ranks[0], 6);
        Assert.Equal(1.0 / 3.0, r.Ranks[1], 6);
        Assert.Equal(1.0 / 3.0, r.Ranks[2], 6);
    }

    [Fact]
    public void Run_Validates_Inputs()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => PageRankProjector.Run(0, new List<(int, int)>()));
        Assert.Throws<ArgumentOutOfRangeException>(() => PageRankProjector.Run(2, new List<(int, int)>(), damping: 0.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => PageRankProjector.Run(2, new List<(int, int)>(), damping: 1.0));
    }
}
