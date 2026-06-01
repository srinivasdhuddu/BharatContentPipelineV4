using System;
using System.Linq;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class CentralityScorerTests
{
    [Fact]
    public void Score_StarGraph_HubHasMaxDegreeCentrality()
    {
        var nodes = new[] { "hub", "a", "b", "c" };
        var edges = new[]
        {
            new CentralityEdge("hub", "a"),
            new CentralityEdge("hub", "b"),
            new CentralityEdge("hub", "c"),
        };

        var r = CentralityScorer.Score(nodes, edges);

        Assert.Equal("hub", r.TopByDegree);
        var hub = r.Rows.Single(x => x.Node == "hub");
        Assert.Equal(3, hub.Degree);
        Assert.Equal(1.0, hub.DegreeCentrality, 6);
    }

    [Fact]
    public void Score_StarGraph_HubHasMaxCloseness()
    {
        var nodes = new[] { "hub", "a", "b", "c" };
        var edges = new[]
        {
            new CentralityEdge("hub", "a"),
            new CentralityEdge("hub", "b"),
            new CentralityEdge("hub", "c"),
        };

        var r = CentralityScorer.Score(nodes, edges);

        Assert.Equal("hub", r.TopByCloseness);
        // hub: sum of distances = 3, reachable-1 = 3 → 1.0
        var hub = r.Rows.Single(x => x.Node == "hub");
        Assert.Equal(1.0, hub.Closeness, 6);
    }

    [Fact]
    public void Score_PathGraph_EndpointHasLowerCloseness()
    {
        var nodes = new[] { "a", "b", "c" };
        var edges = new[] { new CentralityEdge("a", "b"), new CentralityEdge("b", "c") };

        var r = CentralityScorer.Score(nodes, edges);

        var a = r.Rows.Single(x => x.Node == "a");
        var b = r.Rows.Single(x => x.Node == "b");
        // a: distances 1 + 2 = 3, reach 3 → 2/3 ≈ 0.667
        // b: distances 1 + 1 = 2, reach 3 → 1.0
        Assert.True(b.Closeness > a.Closeness);
        Assert.Equal(2.0 / 3.0, a.Closeness, 6);
        Assert.Equal(1.0, b.Closeness, 6);
    }

    [Fact]
    public void Score_IsolatedNode_ZeroCloseness()
    {
        var r = CentralityScorer.Score(new[] { "lonely" }, Array.Empty<CentralityEdge>());
        var row = r.Rows[0];
        Assert.Equal(0, row.Degree);
        Assert.Equal(0.0, row.DegreeCentrality);
        Assert.Equal(0.0, row.Closeness);
        Assert.Equal(1, row.ReachableCount);
    }

    [Fact]
    public void Score_SelfLoopIgnored()
    {
        var r = CentralityScorer.Score(
            new[] { "a", "b" },
            new[] { new CentralityEdge("a", "a"), new CentralityEdge("a", "b") });
        var a = r.Rows.Single(x => x.Node == "a");
        Assert.Equal(1, a.Degree);
    }

    [Fact]
    public void Score_DisconnectedReach_SmallerComponentSmallerReach()
    {
        var nodes = new[] { "a", "b", "x" };
        var edges = new[] { new CentralityEdge("a", "b") };

        var r = CentralityScorer.Score(nodes, edges);

        var x = r.Rows.Single(z => z.Node == "x");
        Assert.Equal(1, x.ReachableCount);
        Assert.Equal(0.0, x.Closeness);
    }

    [Fact]
    public void Score_DegreeCentralityNormalisedByNMinus1()
    {
        var nodes = new[] { "a", "b", "c", "d" };
        var edges = new[] { new CentralityEdge("a", "b") };

        var r = CentralityScorer.Score(nodes, edges);

        var a = r.Rows.Single(x => x.Node == "a");
        Assert.Equal(1.0 / 3.0, a.DegreeCentrality, 6);
    }

    [Fact]
    public void Score_EmptyNodes_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            CentralityScorer.Score(Array.Empty<string>(), Array.Empty<CentralityEdge>()));
    }

    [Fact]
    public void Score_EdgeWithUnknownNode_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            CentralityScorer.Score(new[] { "a" }, new[] { new CentralityEdge("a", "ghost") }));
    }

    [Fact]
    public void Score_NullArgs_Throw()
    {
        Assert.Throws<ArgumentNullException>(() =>
            CentralityScorer.Score(null!, Array.Empty<CentralityEdge>()));
        Assert.Throws<ArgumentNullException>(() =>
            CentralityScorer.Score(Array.Empty<string>(), null!));
    }
}
