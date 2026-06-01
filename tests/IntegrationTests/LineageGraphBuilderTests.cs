using System;
using System.Linq;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class LineageGraphBuilderTests
{
    [Fact]
    public void Build_Null_Throws() =>
        Assert.Throws<ArgumentNullException>(() => LineageGraphBuilder.Build(null!));

    [Fact]
    public void Edge_EmptyParent_Throws() =>
        Assert.Throws<ArgumentException>(() => new LineageEdge(" ", "x"));

    [Fact]
    public void Build_Empty_NoNodes()
    {
        var report = LineageGraphBuilder.Build(Array.Empty<LineageEdge>());
        Assert.Equal(0, report.NodeCount);
        Assert.Contains("VL.cog.lineage", report.Reason);
    }

    [Fact]
    public void Build_SelfEdge_Throws() =>
        Assert.Throws<ArgumentException>(() => LineageGraphBuilder.Build(new[] { new LineageEdge("a", "a") }));

    [Fact]
    public void Build_Cycle_Throws() =>
        Assert.Throws<ArgumentException>(() => LineageGraphBuilder.Build(new[]
        {
            new LineageEdge("a", "b"),
            new LineageEdge("b", "a"),
        }));

    [Fact]
    public void Build_Chain_Depth()
    {
        // a → b → c → d
        var report = LineageGraphBuilder.Build(new[]
        {
            new LineageEdge("a", "b"),
            new LineageEdge("b", "c"),
            new LineageEdge("c", "d"),
        });
        Assert.Equal(3, report.MaxDepth);
        Assert.Equal(0, report.Rows.Single(r => r.Name == "a").Depth);
        Assert.Equal(3, report.Rows.Single(r => r.Name == "d").Depth);
    }

    [Fact]
    public void Build_RootsLeaves()
    {
        // a → c, b → c → d
        var report = LineageGraphBuilder.Build(new[]
        {
            new LineageEdge("a", "c"),
            new LineageEdge("b", "c"),
            new LineageEdge("c", "d"),
        });
        Assert.Equal(2, report.RootCount);
        Assert.Equal(1, report.LeafCount);
    }

    [Fact]
    public void Build_DiamondMaxDepth()
    {
        // a → b, a → c, b → d, c → d
        var report = LineageGraphBuilder.Build(new[]
        {
            new LineageEdge("a", "b"),
            new LineageEdge("a", "c"),
            new LineageEdge("b", "d"),
            new LineageEdge("c", "d"),
        });
        Assert.Equal(2, report.MaxDepth);
    }

    [Fact]
    public void Build_ParentChildCounts()
    {
        var report = LineageGraphBuilder.Build(new[]
        {
            new LineageEdge("a", "x"),
            new LineageEdge("b", "x"),
            new LineageEdge("x", "y"),
        });
        Assert.Equal(2, report.Rows.Single(r => r.Name == "x").ParentCount);
        Assert.Equal(1, report.Rows.Single(r => r.Name == "x").ChildCount);
    }

    [Fact]
    public void Build_NodeAndEdgeCounts()
    {
        var report = LineageGraphBuilder.Build(new[]
        {
            new LineageEdge("a", "b"),
            new LineageEdge("b", "c"),
        });
        Assert.Equal(3, report.NodeCount);
        Assert.Equal(2, report.EdgeCount);
    }
}
