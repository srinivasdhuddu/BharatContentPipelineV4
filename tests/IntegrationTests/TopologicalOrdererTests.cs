using System;
using System.Linq;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class TopologicalOrdererTests
{
    [Fact]
    public void Order_LinearChain_ProducesExactOrder()
    {
        var nodes = new[] { "a", "b", "c", "d" };
        var edges = new[] { new TopoEdge("a", "b"), new TopoEdge("b", "c"), new TopoEdge("c", "d") };

        var r = TopologicalOrderer.Order(nodes, edges);

        Assert.False(r.HasCycle);
        Assert.Equal(new[] { "a", "b", "c", "d" }, r.Order);
        Assert.Empty(r.CycleNodes);
        Assert.Equal(4, r.NodeCount);
        Assert.Equal(3, r.EdgeCount);
        Assert.Contains("VL.cog.topo", r.Reason);
    }

    [Fact]
    public void Order_DiamondGraph_RespectsAllConstraints()
    {
        var nodes = new[] { "a", "b", "c", "d" };
        var edges = new[]
        {
            new TopoEdge("a", "b"), new TopoEdge("a", "c"),
            new TopoEdge("b", "d"), new TopoEdge("c", "d"),
        };

        var r = TopologicalOrderer.Order(nodes, edges);

        Assert.False(r.HasCycle);
        Assert.Equal("a", r.Order[0]);
        Assert.Equal("d", r.Order[3]);
        var ord = r.Order.ToList();
        Assert.True(ord.IndexOf("b") < ord.IndexOf("d"));
        Assert.True(ord.IndexOf("c") < ord.IndexOf("d"));
    }

    [Fact]
    public void Order_CycleDetected_ReportsUnresolvedNodes()
    {
        var nodes = new[] { "a", "b", "c" };
        var edges = new[]
        {
            new TopoEdge("a", "b"), new TopoEdge("b", "c"), new TopoEdge("c", "a"),
        };

        var r = TopologicalOrderer.Order(nodes, edges);

        Assert.True(r.HasCycle);
        Assert.Empty(r.Order);
        Assert.Equal(3, r.CycleNodes.Count);
        Assert.Contains("cycle", r.Reason);
    }

    [Fact]
    public void Order_DisconnectedComponents_StableByInputOrder()
    {
        var nodes = new[] { "x", "a", "b", "y" };
        var edges = new[] { new TopoEdge("a", "b") };

        var r = TopologicalOrderer.Order(nodes, edges);

        Assert.False(r.HasCycle);
        Assert.Equal("x", r.Order[0]);
        var ord = r.Order.ToList();
        Assert.True(ord.IndexOf("a") < ord.IndexOf("b"));
    }

    [Fact]
    public void Order_EmptyGraph_OkayWithEmptyOrder()
    {
        var r = TopologicalOrderer.Order(Array.Empty<string>(), Array.Empty<TopoEdge>());

        Assert.False(r.HasCycle);
        Assert.Empty(r.Order);
        Assert.Equal(0, r.NodeCount);
    }

    [Fact]
    public void Order_DuplicateNodes_DedupedPreservingFirst()
    {
        var nodes = new[] { "a", "b", "a" };
        var r = TopologicalOrderer.Order(nodes, Array.Empty<TopoEdge>());
        Assert.Equal(2, r.NodeCount);
    }

    [Fact]
    public void Order_EdgeReferencingMissingNode_Throws()
    {
        var nodes = new[] { "a" };
        var edges = new[] { new TopoEdge("a", "ghost") };
        Assert.Throws<ArgumentException>(() => TopologicalOrderer.Order(nodes, edges));
    }

    [Fact]
    public void Order_PartialCycle_LinearPrefixDropped()
    {
        // a -> b -> c -> b is a cycle b<->c; only a starts with indeg 0,
        // but cycle prevents full linearisation, so order is empty.
        var nodes = new[] { "a", "b", "c" };
        var edges = new[]
        {
            new TopoEdge("a", "b"), new TopoEdge("b", "c"), new TopoEdge("c", "b"),
        };

        var r = TopologicalOrderer.Order(nodes, edges);

        Assert.True(r.HasCycle);
        Assert.Contains("b", r.CycleNodes);
        Assert.Contains("c", r.CycleNodes);
        Assert.DoesNotContain("a", r.CycleNodes);
    }

    [Fact]
    public void Order_NullArguments_Throw()
    {
        Assert.Throws<ArgumentNullException>(() => TopologicalOrderer.Order(null!, Array.Empty<TopoEdge>()));
        Assert.Throws<ArgumentNullException>(() => TopologicalOrderer.Order(Array.Empty<string>(), null!));
    }

    [Fact]
    public void Order_BlankNodeId_Throws()
    {
        Assert.Throws<ArgumentException>(() => TopologicalOrderer.Order(new[] { " " }, Array.Empty<TopoEdge>()));
    }
}
