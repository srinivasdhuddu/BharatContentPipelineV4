using System;
using System.Linq;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class ConcurrencyOrderingProjectorTests
{
    [Fact]
    public void Project_LinearChain_TransitivelyClosed()
    {
        var events = new[] { "a", "b", "c" };
        var edges = new[] { new HappensBeforeEdge("a", "b"), new HappensBeforeEdge("b", "c") };

        var r = ConcurrencyOrderingProjector.Project(events, edges);

        Assert.False(r.HasCycle);
        Assert.Equal(3, r.TransitivePairCount); // a<b, b<c, a<c
        Assert.Contains(r.Pairs, p => p.Before == "a" && p.After == "c");
        Assert.Empty(r.Concurrent);
        Assert.Contains("VL.cog.hb", r.Reason);
    }

    [Fact]
    public void Project_DisjointEvents_AllConcurrent()
    {
        var events = new[] { "a", "b" };

        var r = ConcurrencyOrderingProjector.Project(events, Array.Empty<HappensBeforeEdge>());

        Assert.False(r.HasCycle);
        Assert.Empty(r.Pairs);
        Assert.Single(r.Concurrent);
    }

    [Fact]
    public void Project_DiamondHb_TipDominatesAll()
    {
        var events = new[] { "s", "a", "b", "t" };
        var edges = new[]
        {
            new HappensBeforeEdge("s", "a"), new HappensBeforeEdge("s", "b"),
            new HappensBeforeEdge("a", "t"), new HappensBeforeEdge("b", "t"),
        };

        var r = ConcurrencyOrderingProjector.Project(events, edges);

        Assert.Contains(r.Pairs, p => p.Before == "s" && p.After == "t");
        Assert.Contains(r.Concurrent, p => (p.Before == "a" && p.After == "b") || (p.Before == "b" && p.After == "a"));
    }

    [Fact]
    public void Project_Cycle_Detected()
    {
        var events = new[] { "a", "b" };
        var edges = new[] { new HappensBeforeEdge("a", "b"), new HappensBeforeEdge("b", "a") };

        var r = ConcurrencyOrderingProjector.Project(events, edges);

        Assert.True(r.HasCycle);
    }

    [Fact]
    public void Project_SelfEdge_Throws()
    {
        Assert.Throws<ArgumentException>(() => ConcurrencyOrderingProjector.Project(
            new[] { "a" },
            new[] { new HappensBeforeEdge("a", "a") }));
    }

    [Fact]
    public void Project_UnknownEdgeNode_Throws()
    {
        Assert.Throws<ArgumentException>(() => ConcurrencyOrderingProjector.Project(
            new[] { "a" },
            new[] { new HappensBeforeEdge("a", "ghost") }));
    }

    [Fact]
    public void Project_ConcurrentPairsListedOnce()
    {
        // No edges among 3 events -> concurrent pairs = C(3,2) = 3.
        var r = ConcurrencyOrderingProjector.Project(
            new[] { "a", "b", "c" },
            Array.Empty<HappensBeforeEdge>());

        Assert.Equal(3, r.Concurrent.Count);
    }

    [Fact]
    public void Project_EmptyEvents_OkayWithEmptyClosure()
    {
        var r = ConcurrencyOrderingProjector.Project(Array.Empty<string>(), Array.Empty<HappensBeforeEdge>());
        Assert.Equal(0, r.EventCount);
        Assert.Empty(r.Pairs);
    }

    [Fact]
    public void Project_NullArgs_Throw()
    {
        Assert.Throws<ArgumentNullException>(() =>
            ConcurrencyOrderingProjector.Project(null!, Array.Empty<HappensBeforeEdge>()));
        Assert.Throws<ArgumentNullException>(() =>
            ConcurrencyOrderingProjector.Project(Array.Empty<string>(), null!));
    }

    [Fact]
    public void Project_DirectEdgeCountMatchesInput()
    {
        var edges = new[]
        {
            new HappensBeforeEdge("a", "b"),
            new HappensBeforeEdge("b", "c"),
        };

        var r = ConcurrencyOrderingProjector.Project(new[] { "a", "b", "c" }, edges);

        Assert.Equal(2, r.DirectEdgeCount);
    }
}
