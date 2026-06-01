using System;
using System.Linq;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class CutVertexDetectorTests
{
    [Fact]
    public void Detect_PathGraph_MiddleIsArticulation()
    {
        var nodes = new[] { "a", "b", "c" };
        var edges = new[] { new CutEdge("a", "b"), new CutEdge("b", "c") };

        var r = CutVertexDetector.Detect(nodes, edges);

        Assert.Single(r.Articulations, "b");
        Assert.Equal(2, r.Bridges.Count);
        Assert.Contains("VL.cog.cut", r.Reason);
    }

    [Fact]
    public void Detect_Cycle_HasNoArticulationsOrBridges()
    {
        var nodes = new[] { "a", "b", "c" };
        var edges = new[]
        {
            new CutEdge("a", "b"), new CutEdge("b", "c"), new CutEdge("c", "a"),
        };

        var r = CutVertexDetector.Detect(nodes, edges);

        Assert.Empty(r.Articulations);
        Assert.Empty(r.Bridges);
    }

    [Fact]
    public void Detect_BridgeBetweenTwoCycles_DetectsBoth()
    {
        // (a-b-c-a) -- d -- (e-f-g-e)  with bridge c-d and d-e
        var nodes = new[] { "a", "b", "c", "d", "e", "f", "g" };
        var edges = new[]
        {
            new CutEdge("a", "b"), new CutEdge("b", "c"), new CutEdge("c", "a"),
            new CutEdge("c", "d"),
            new CutEdge("d", "e"),
            new CutEdge("e", "f"), new CutEdge("f", "g"), new CutEdge("g", "e"),
        };

        var r = CutVertexDetector.Detect(nodes, edges);

        Assert.Contains("c", r.Articulations);
        Assert.Contains("d", r.Articulations);
        Assert.Contains("e", r.Articulations);
        Assert.Equal(2, r.Bridges.Count);
    }

    [Fact]
    public void Detect_StarGraph_HubIsArticulation_AllEdgesBridges()
    {
        var nodes = new[] { "h", "a", "b", "c" };
        var edges = new[]
        {
            new CutEdge("h", "a"), new CutEdge("h", "b"), new CutEdge("h", "c"),
        };

        var r = CutVertexDetector.Detect(nodes, edges);

        Assert.Single(r.Articulations, "h");
        Assert.Equal(3, r.Bridges.Count);
    }

    [Fact]
    public void Detect_SingleEdge_BothEndpointsAreLeaves_NoArticulations()
    {
        var r = CutVertexDetector.Detect(
            new[] { "a", "b" },
            new[] { new CutEdge("a", "b") });

        Assert.Empty(r.Articulations);
        Assert.Single(r.Bridges);
    }

    [Fact]
    public void Detect_DisconnectedComponents_HandledIndependently()
    {
        var nodes = new[] { "a", "b", "c", "x", "y", "z" };
        var edges = new[]
        {
            new CutEdge("a", "b"), new CutEdge("b", "c"),
            new CutEdge("x", "y"), new CutEdge("y", "z"),
        };

        var r = CutVertexDetector.Detect(nodes, edges);

        Assert.Contains("b", r.Articulations);
        Assert.Contains("y", r.Articulations);
        Assert.Equal(4, r.Bridges.Count);
    }

    [Fact]
    public void Detect_ParallelEdgesEliminateBridge()
    {
        // Two parallel edges between a-b mean removing one still leaves them connected.
        var nodes = new[] { "a", "b" };
        var edges = new[] { new CutEdge("a", "b"), new CutEdge("a", "b") };

        var r = CutVertexDetector.Detect(nodes, edges);

        Assert.Empty(r.Bridges);
        Assert.Empty(r.Articulations);
    }

    [Fact]
    public void Detect_IsolatedNode_NoArticulation()
    {
        var r = CutVertexDetector.Detect(new[] { "lonely" }, Array.Empty<CutEdge>());
        Assert.Empty(r.Articulations);
        Assert.Empty(r.Bridges);
    }

    [Fact]
    public void Detect_EdgeWithUnknownNode_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            CutVertexDetector.Detect(new[] { "a" }, new[] { new CutEdge("a", "ghost") }));
    }

    [Fact]
    public void Detect_NullArgs_Throw()
    {
        Assert.Throws<ArgumentNullException>(() => CutVertexDetector.Detect(null!, Array.Empty<CutEdge>()));
        Assert.Throws<ArgumentNullException>(() => CutVertexDetector.Detect(Array.Empty<string>(), null!));
    }
}
