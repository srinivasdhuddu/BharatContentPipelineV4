using System;
using System.Linq;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class CriticalPathProjectorTests
{
    [Fact]
    public void Project_NullActivities_Throws() =>
        Assert.Throws<ArgumentNullException>(() => CriticalPathProjector.Project(null!, Array.Empty<GraphEdge>()));

    [Fact]
    public void Activity_NegativeDuration_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new Activity("a", -1));

    [Fact]
    public void Project_Empty_ZeroDuration()
    {
        var report = CriticalPathProjector.Project(Array.Empty<Activity>(), Array.Empty<GraphEdge>());
        Assert.Equal(0, report.TotalDuration);
        Assert.Empty(report.CriticalPath);
        Assert.Contains("VL.cog.criticalpath", report.Reason);
    }

    [Fact]
    public void Project_LinearChain_SumDurations()
    {
        // a depends on b depends on c: c(2) → b(3) → a(5), total 10
        var acts = new[] { new Activity("a", 5), new Activity("b", 3), new Activity("c", 2) };
        var edges = new[] { new GraphEdge("a", "b"), new GraphEdge("b", "c") };
        var report = CriticalPathProjector.Project(acts, edges);
        Assert.Equal(10, report.TotalDuration, 5);
        Assert.Equal(new[] { "c", "b", "a" }, report.CriticalPath);
    }

    [Fact]
    public void Project_DiamondPicksLongerBranch()
    {
        //    c
        //   / \
        //  a   b   (a, b both depend on c; d depends on a and b)
        //   \ /
        //    d
        var acts = new[]
        {
            new Activity("c", 1),
            new Activity("a", 10),
            new Activity("b", 2),
            new Activity("d", 1),
        };
        var edges = new[]
        {
            new GraphEdge("a", "c"),
            new GraphEdge("b", "c"),
            new GraphEdge("d", "a"),
            new GraphEdge("d", "b"),
        };
        var report = CriticalPathProjector.Project(acts, edges);
        Assert.Equal(12, report.TotalDuration, 5); // c+a+d = 1+10+1
        Assert.Contains("a", report.CriticalPath);
        Assert.DoesNotContain("b", report.CriticalPath);
    }

    [Fact]
    public void Project_SingleActivity_PathIsSelf()
    {
        var report = CriticalPathProjector.Project(new[] { new Activity("solo", 7) }, Array.Empty<GraphEdge>());
        Assert.Equal(7, report.TotalDuration, 5);
        Assert.Equal(new[] { "solo" }, report.CriticalPath);
    }

    [Fact]
    public void Project_Cycle_Throws()
    {
        var acts = new[] { new Activity("a", 1), new Activity("b", 1) };
        var edges = new[] { new GraphEdge("a", "b"), new GraphEdge("b", "a") };
        Assert.Throws<ArgumentException>(() => CriticalPathProjector.Project(acts, edges));
    }

    [Fact]
    public void Project_EarliestFinishComputed()
    {
        var acts = new[] { new Activity("a", 5), new Activity("b", 3) };
        var edges = new[] { new GraphEdge("a", "b") };
        var report = CriticalPathProjector.Project(acts, edges);
        Assert.Equal(3, report.EarliestFinish["b"], 5);
        Assert.Equal(8, report.EarliestFinish["a"], 5);
    }

    [Fact]
    public void Project_UnknownEdge_Throws()
    {
        var acts = new[] { new Activity("a", 1) };
        var edges = new[] { new GraphEdge("a", "ghost") };
        Assert.Throws<ArgumentException>(() => CriticalPathProjector.Project(acts, edges));
    }

    [Fact]
    public void Project_ParallelActivities_LongerOneCritical()
    {
        var acts = new[] { new Activity("short", 1), new Activity("long", 10) };
        var report = CriticalPathProjector.Project(acts, Array.Empty<GraphEdge>());
        Assert.Equal(10, report.TotalDuration, 5);
        Assert.Equal(new[] { "long" }, report.CriticalPath);
    }
}
