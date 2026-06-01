using System;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class DependencyGraphAnalyzerTests
{
    [Fact]
    public void Analyze_NullNodes_Throws() =>
        Assert.Throws<ArgumentNullException>(() => DependencyGraphAnalyzer.Analyze(null!, Array.Empty<GraphEdge>()));

    [Fact]
    public void Analyze_NullEdges_Throws() =>
        Assert.Throws<ArgumentNullException>(() => DependencyGraphAnalyzer.Analyze(Array.Empty<string>(), null!));

    [Fact]
    public void Edge_BlankNode_Throws() =>
        Assert.Throws<ArgumentException>(() => new GraphEdge("", "x"));

    [Fact]
    public void Analyze_EmptyGraph_AcyclicEmptyOrder()
    {
        var report = DependencyGraphAnalyzer.Analyze(Array.Empty<string>(), Array.Empty<GraphEdge>());
        Assert.True(report.IsAcyclic);
        Assert.Empty(report.TopologicalOrder);
        Assert.Contains("VL.cog.depgraph", report.Reason);
    }

    [Fact]
    public void Analyze_LinearChain_Topological()
    {
        // a depends on b depends on c → emit c, b, a
        var nodes = new[] { "a", "b", "c" };
        var edges = new[] { new GraphEdge("a", "b"), new GraphEdge("b", "c") };
        var report = DependencyGraphAnalyzer.Analyze(nodes, edges);
        Assert.True(report.IsAcyclic);
        Assert.Equal(new[] { "c", "b", "a" }, report.TopologicalOrder);
    }

    [Fact]
    public void Analyze_Cycle_Detected()
    {
        var nodes = new[] { "a", "b" };
        var edges = new[] { new GraphEdge("a", "b"), new GraphEdge("b", "a") };
        var report = DependencyGraphAnalyzer.Analyze(nodes, edges);
        Assert.False(report.IsAcyclic);
        Assert.Empty(report.TopologicalOrder);
        Assert.Equal(2, report.CycleNodes.Count);
    }

    [Fact]
    public void Analyze_UnknownEdgeNode_Throws()
    {
        var nodes = new[] { "a" };
        var edges = new[] { new GraphEdge("a", "ghost") };
        Assert.Throws<ArgumentException>(() => DependencyGraphAnalyzer.Analyze(nodes, edges));
    }

    [Fact]
    public void Analyze_IndegreeReported()
    {
        var nodes = new[] { "a", "b", "c" };
        var edges = new[] { new GraphEdge("a", "b"), new GraphEdge("a", "c") };
        var report = DependencyGraphAnalyzer.Analyze(nodes, edges);
        Assert.Equal(2, report.InDegree["a"]);
        Assert.Equal(0, report.InDegree["b"]);
    }

    [Fact]
    public void Analyze_TieBreakAlphabetical()
    {
        var nodes = new[] { "z", "a", "m" };
        var report = DependencyGraphAnalyzer.Analyze(nodes, Array.Empty<GraphEdge>());
        Assert.Equal(new[] { "a", "m", "z" }, report.TopologicalOrder);
    }

    [Fact]
    public void Analyze_EdgeCount()
    {
        var report = DependencyGraphAnalyzer.Analyze(new[] { "a", "b" }, new[] { new GraphEdge("a", "b") });
        Assert.Equal(1, report.EdgeCount);
        Assert.Equal(2, report.NodeCount);
    }
}
