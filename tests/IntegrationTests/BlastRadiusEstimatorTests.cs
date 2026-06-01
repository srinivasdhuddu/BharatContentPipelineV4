using System;
using System.Linq;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class BlastRadiusEstimatorTests
{
    [Fact]
    public void Estimate_NullNodes_Throws() =>
        Assert.Throws<ArgumentNullException>(() => BlastRadiusEstimator.Estimate(null!, Array.Empty<GraphEdge>(), "x"));

    [Fact]
    public void Estimate_NullEdges_Throws() =>
        Assert.Throws<ArgumentNullException>(() => BlastRadiusEstimator.Estimate(Array.Empty<string>(), null!, "x"));

    [Fact]
    public void Estimate_BlankFailedNode_Throws() =>
        Assert.Throws<ArgumentException>(() => BlastRadiusEstimator.Estimate(new[] { "a" }, Array.Empty<GraphEdge>(), ""));

    [Fact]
    public void Estimate_UnknownFailedNode_Throws() =>
        Assert.Throws<ArgumentException>(() => BlastRadiusEstimator.Estimate(new[] { "a" }, Array.Empty<GraphEdge>(), "ghost"));

    [Fact]
    public void Estimate_NoDependents_EmptyAffected()
    {
        var report = BlastRadiusEstimator.Estimate(new[] { "a", "b" }, Array.Empty<GraphEdge>(), "a");
        Assert.Equal(0, report.AffectedCount);
        Assert.Equal(0, report.DirectDependentCount);
        Assert.Contains("VL.cog.blastradius", report.Reason);
    }

    [Fact]
    public void Estimate_DirectDependents()
    {
        // a depends on c, b depends on c → failure of c affects {a, b}
        var nodes = new[] { "a", "b", "c" };
        var edges = new[] { new GraphEdge("a", "c"), new GraphEdge("b", "c") };
        var report = BlastRadiusEstimator.Estimate(nodes, edges, "c");
        Assert.Equal(2, report.AffectedCount);
        Assert.Equal(2, report.DirectDependentCount);
        Assert.Equal(1, report.MaxDepth);
    }

    [Fact]
    public void Estimate_TransitiveDependents()
    {
        // chain: a→b→c→d (a depends on b, b on c, c on d). Fail d → affected {a,b,c}.
        var nodes = new[] { "a", "b", "c", "d" };
        var edges = new[]
        {
            new GraphEdge("a", "b"),
            new GraphEdge("b", "c"),
            new GraphEdge("c", "d"),
        };
        var report = BlastRadiusEstimator.Estimate(nodes, edges, "d");
        Assert.Equal(3, report.AffectedCount);
        Assert.Equal(1, report.DirectDependentCount);
        Assert.Equal(3, report.MaxDepth);
    }

    [Fact]
    public void Estimate_DepthMapPopulated()
    {
        var nodes = new[] { "a", "b", "c" };
        var edges = new[] { new GraphEdge("a", "b"), new GraphEdge("b", "c") };
        var report = BlastRadiusEstimator.Estimate(nodes, edges, "c");
        Assert.Equal(0, report.DepthByNode["c"]);
        Assert.Equal(1, report.DepthByNode["b"]);
        Assert.Equal(2, report.DepthByNode["a"]);
    }

    [Fact]
    public void Estimate_ExcludesFailedNodeFromAffected()
    {
        var nodes = new[] { "a", "b" };
        var edges = new[] { new GraphEdge("a", "b") };
        var report = BlastRadiusEstimator.Estimate(nodes, edges, "b");
        Assert.DoesNotContain("b", report.Affected);
    }

    [Fact]
    public void Estimate_UnknownEdgeNode_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            BlastRadiusEstimator.Estimate(new[] { "a" }, new[] { new GraphEdge("a", "ghost") }, "a"));
    }
}
