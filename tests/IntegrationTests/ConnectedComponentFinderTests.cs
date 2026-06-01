using System;
using System.Linq;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class ConnectedComponentFinderTests
{
    [Fact]
    public void Find_SingleComponent_AllNodesGrouped()
    {
        var nodes = new[] { "a", "b", "c" };
        var edges = new[] { new ComponentEdge("a", "b"), new ComponentEdge("b", "c") };

        var r = ConnectedComponentFinder.Find(nodes, edges);

        Assert.Equal(1, r.ComponentCount);
        Assert.Equal(3, r.LargestSize);
        Assert.Equal(3, r.Components[0].Members.Count);
        Assert.Contains("VL.cog.cc", r.Reason);
    }

    [Fact]
    public void Find_TwoComponents_Separated()
    {
        var nodes = new[] { "a", "b", "x", "y" };
        var edges = new[] { new ComponentEdge("a", "b"), new ComponentEdge("x", "y") };

        var r = ConnectedComponentFinder.Find(nodes, edges);

        Assert.Equal(2, r.ComponentCount);
        Assert.Equal(2, r.LargestSize);
        Assert.All(r.Components, c => Assert.Equal(2, c.Size));
    }

    [Fact]
    public void Find_IsolatedNodes_EachOwnComponent()
    {
        var nodes = new[] { "a", "b", "c" };
        var r = ConnectedComponentFinder.Find(nodes, Array.Empty<ComponentEdge>());

        Assert.Equal(3, r.ComponentCount);
        Assert.Equal(1, r.LargestSize);
    }

    [Fact]
    public void Find_ComponentIdsSequentialFromZero()
    {
        var r = ConnectedComponentFinder.Find(
            new[] { "a", "b" },
            new[] { new ComponentEdge("a", "b") });
        Assert.Equal(0, r.Components[0].ComponentId);
    }

    [Fact]
    public void Find_StableMemberOrder_FollowsInputNodeOrder()
    {
        var nodes = new[] { "z", "a", "m" };
        var edges = new[] { new ComponentEdge("z", "a"), new ComponentEdge("a", "m") };

        var r = ConnectedComponentFinder.Find(nodes, edges);

        Assert.Equal(new[] { "z", "a", "m" }, r.Components[0].Members);
    }

    [Fact]
    public void Find_DuplicateEdges_IdempotentResult()
    {
        var nodes = new[] { "a", "b" };
        var edges = new[] { new ComponentEdge("a", "b"), new ComponentEdge("a", "b") };

        var r = ConnectedComponentFinder.Find(nodes, edges);

        Assert.Equal(1, r.ComponentCount);
    }

    [Fact]
    public void Find_EmptyNodes_ZeroComponents()
    {
        var r = ConnectedComponentFinder.Find(Array.Empty<string>(), Array.Empty<ComponentEdge>());
        Assert.Equal(0, r.ComponentCount);
        Assert.Equal(0, r.LargestSize);
    }

    [Fact]
    public void Find_EdgeWithUnknownNode_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            ConnectedComponentFinder.Find(new[] { "a" }, new[] { new ComponentEdge("a", "ghost") }));
    }

    [Fact]
    public void Find_NullArgs_Throw()
    {
        Assert.Throws<ArgumentNullException>(() => ConnectedComponentFinder.Find(null!, Array.Empty<ComponentEdge>()));
        Assert.Throws<ArgumentNullException>(() => ConnectedComponentFinder.Find(Array.Empty<string>(), null!));
    }

    [Fact]
    public void Find_LargeChain_SingleComponent()
    {
        var nodes = Enumerable.Range(0, 50).Select(i => $"n{i}").ToArray();
        var edges = Enumerable.Range(0, 49).Select(i => new ComponentEdge($"n{i}", $"n{i + 1}")).ToArray();

        var r = ConnectedComponentFinder.Find(nodes, edges);

        Assert.Equal(1, r.ComponentCount);
        Assert.Equal(50, r.LargestSize);
    }
}
