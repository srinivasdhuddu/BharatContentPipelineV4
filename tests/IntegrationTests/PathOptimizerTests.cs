using System;
using System.Linq;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class PathOptimizerTests
{
    private static WeightedGraphEdge[] Diamond() => new[]
    {
        new WeightedGraphEdge("a", "b", 1),
        new WeightedGraphEdge("a", "c", 4),
        new WeightedGraphEdge("b", "c", 2),
        new WeightedGraphEdge("c", "d", 1),
        new WeightedGraphEdge("b", "d", 5),
    };

    [Fact]
    public void Optimize_FindsShortestPath()
    {
        var r = PathOptimizer.Optimize(Diamond(), "a", "d");
        Assert.True(r.Reachable);
        Assert.Equal(4, r.TotalCost, 6);
        Assert.Equal(new[] { "a", "b", "c", "d" }, r.Path);
        Assert.Equal(3, r.Hops);
    }

    [Fact]
    public void Optimize_SourceEqualsTarget_ZeroCost()
    {
        var r = PathOptimizer.Optimize(Diamond(), "a", "a");
        Assert.True(r.Reachable);
        Assert.Equal(0, r.TotalCost, 6);
        Assert.Equal(0, r.Hops);
        Assert.Equal(new[] { "a" }, r.Path);
    }

    [Fact]
    public void Optimize_UnreachableTarget()
    {
        var r = PathOptimizer.Optimize(Diamond(), "a", "z");
        Assert.False(r.Reachable);
        Assert.True(double.IsPositiveInfinity(r.TotalCost));
        Assert.Empty(r.Path);
    }

    [Fact]
    public void Optimize_NodeAndEdgeCounts()
    {
        var r = PathOptimizer.Optimize(Diamond(), "a", "d");
        Assert.Equal(4, r.NodeCount);
        Assert.Equal(5, r.EdgeCount);
    }

    [Fact]
    public void Optimize_DirectEdgeWins()
    {
        var edges = new[]
        {
            new WeightedGraphEdge("a", "b", 1),
            new WeightedGraphEdge("a", "c", 5),
            new WeightedGraphEdge("b", "c", 1),
        };
        var r = PathOptimizer.Optimize(edges, "a", "c");
        Assert.Equal(2, r.TotalCost, 6);
        Assert.Equal(new[] { "a", "b", "c" }, r.Path);
    }

    [Fact]
    public void Optimize_ZeroWeightEdgeAllowed()
    {
        var edges = new[] { new WeightedGraphEdge("a", "b", 0) };
        var r = PathOptimizer.Optimize(edges, "a", "b");
        Assert.Equal(0, r.TotalCost, 6);
    }

    [Fact]
    public void Optimize_ReasonContainsNamespace()
    {
        var r = PathOptimizer.Optimize(Diamond(), "a", "d");
        Assert.Contains("VL.cog.path", r.Reason);
    }

    [Fact]
    public void Optimize_RejectsBlankSource()
    {
        Assert.Throws<ArgumentException>(() => PathOptimizer.Optimize(Diamond(), "", "d"));
    }

    [Fact]
    public void Edge_RejectsNegativeWeight()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new WeightedGraphEdge("a", "b", -1));
    }

    [Fact]
    public void Optimize_EmptyEdgesUnreachableUnlessSelfLoop()
    {
        var r = PathOptimizer.Optimize(Array.Empty<WeightedGraphEdge>(), "a", "b");
        Assert.False(r.Reachable);
    }
}
