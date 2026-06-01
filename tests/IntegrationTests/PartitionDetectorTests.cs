using System;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class PartitionDetectorTests
{
    [Fact]
    public void Null_nodes_throws()
        => Assert.Throws<ArgumentNullException>(
            () => PartitionDetector.Detect(null!, Array.Empty<ReachabilityEdge>()));

    [Fact]
    public void Null_edges_throws()
        => Assert.Throws<ArgumentNullException>(
            () => PartitionDetector.Detect(Array.Empty<string>(), null!));

    [Fact]
    public void Empty_nodes_yields_empty_report()
    {
        var r = PartitionDetector.Detect(Array.Empty<string>(), Array.Empty<ReachabilityEdge>());
        Assert.Empty(r.Components);
        Assert.False(r.IsPartitioned);
    }

    [Fact]
    public void Fully_connected_one_component()
    {
        var r = PartitionDetector.Detect(
            new[] { "a", "b", "c" },
            new[] { new ReachabilityEdge("a", "b"), new ReachabilityEdge("b", "c") });
        Assert.False(r.IsPartitioned);
        Assert.Equal(1, r.ComponentCount);
        Assert.Equal(3, r.LargestComponentSize);
    }

    [Fact]
    public void Disconnected_partition_detected()
    {
        var r = PartitionDetector.Detect(
            new[] { "a", "b", "c", "d" },
            new[] { new ReachabilityEdge("a", "b"), new ReachabilityEdge("c", "d") });
        Assert.True(r.IsPartitioned);
        Assert.Equal(2, r.ComponentCount);
    }

    [Fact]
    public void Singletons_when_no_edges()
    {
        var r = PartitionDetector.Detect(new[] { "a", "b", "c" }, Array.Empty<ReachabilityEdge>());
        Assert.True(r.IsPartitioned);
        Assert.Equal(3, r.ComponentCount);
    }

    [Fact]
    public void Largest_component_listed_first()
    {
        var r = PartitionDetector.Detect(
            new[] { "lone", "a", "b", "c" },
            new[] { new ReachabilityEdge("a", "b"), new ReachabilityEdge("b", "c") });
        Assert.Equal(3, r.LargestComponentSize);
        Assert.Equal(3, r.Components[0].Nodes.Count);
    }

    [Fact]
    public void Reason_carries_namespace()
    {
        var r = PartitionDetector.Detect(new[] { "a" }, Array.Empty<ReachabilityEdge>());
        Assert.Contains("VL.cog.partition", r.Reason);
    }

    [Fact]
    public void Determinism()
    {
        var nodes = new[] { "a", "b", "c" };
        var edges = new[] { new ReachabilityEdge("a", "b") };
        var a = PartitionDetector.Detect(nodes, edges);
        var b = PartitionDetector.Detect(nodes, edges);
        Assert.Equal(a.ComponentCount, b.ComponentCount);
    }
}
