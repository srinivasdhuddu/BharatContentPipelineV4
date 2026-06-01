using System;
using System.Linq;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class DeadlockDetectorTests
{
    [Fact]
    public void Detect_SimpleCycle_ReportsDeadlock()
    {
        var threads = new[] { "t1", "t2" };
        var edges = new[] { new WaitForEdge("t1", "t2"), new WaitForEdge("t2", "t1") };

        var r = DeadlockDetector.Detect(threads, edges);

        Assert.True(r.DeadlockDetected);
        Assert.Equal(2, r.CycleThreads.Count);
        Assert.Contains("t1", r.CycleThreads);
        Assert.Contains("t2", r.CycleThreads);
        Assert.Contains("VL.cog.deadlock", r.Reason);
    }

    [Fact]
    public void Detect_AcyclicChain_NoDeadlock()
    {
        var threads = new[] { "a", "b", "c" };
        var edges = new[] { new WaitForEdge("a", "b"), new WaitForEdge("b", "c") };

        var r = DeadlockDetector.Detect(threads, edges);

        Assert.False(r.DeadlockDetected);
        Assert.Empty(r.CycleThreads);
    }

    [Fact]
    public void Detect_ThreeCycle_Detected()
    {
        var threads = new[] { "a", "b", "c" };
        var edges = new[]
        {
            new WaitForEdge("a", "b"), new WaitForEdge("b", "c"), new WaitForEdge("c", "a"),
        };

        var r = DeadlockDetector.Detect(threads, edges);

        Assert.True(r.DeadlockDetected);
        Assert.Equal(3, r.CycleThreads.Count);
    }

    [Fact]
    public void Detect_DisconnectedComponentsCycleStillFound()
    {
        var threads = new[] { "x", "y", "a", "b" };
        var edges = new[]
        {
            new WaitForEdge("x", "y"),
            new WaitForEdge("a", "b"), new WaitForEdge("b", "a"),
        };

        var r = DeadlockDetector.Detect(threads, edges);

        Assert.True(r.DeadlockDetected);
        Assert.Contains("a", r.CycleThreads);
        Assert.Contains("b", r.CycleThreads);
    }

    [Fact]
    public void Detect_NoEdges_NoDeadlock()
    {
        var r = DeadlockDetector.Detect(new[] { "t" }, Array.Empty<WaitForEdge>());
        Assert.False(r.DeadlockDetected);
    }

    [Fact]
    public void Detect_EdgeReferencingMissingThread_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            DeadlockDetector.Detect(new[] { "t" }, new[] { new WaitForEdge("t", "ghost") }));
    }

    [Fact]
    public void Detect_SelfLoop_DetectsSelfDeadlock()
    {
        var r = DeadlockDetector.Detect(new[] { "t" }, new[] { new WaitForEdge("t", "t") });
        Assert.True(r.DeadlockDetected);
        Assert.Contains("t", r.CycleThreads);
    }

    [Fact]
    public void Detect_NullArgs_Throw()
    {
        Assert.Throws<ArgumentNullException>(() => DeadlockDetector.Detect(null!, Array.Empty<WaitForEdge>()));
        Assert.Throws<ArgumentNullException>(() => DeadlockDetector.Detect(Array.Empty<string>(), null!));
    }

    [Fact]
    public void Detect_BlankThreadId_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            DeadlockDetector.Detect(new[] { " " }, Array.Empty<WaitForEdge>()));
    }

    [Fact]
    public void Detect_DiamondNoCycle()
    {
        var threads = new[] { "s", "a", "b", "t" };
        var edges = new[]
        {
            new WaitForEdge("s", "a"), new WaitForEdge("s", "b"),
            new WaitForEdge("a", "t"), new WaitForEdge("b", "t"),
        };

        var r = DeadlockDetector.Detect(threads, edges);

        Assert.False(r.DeadlockDetected);
    }
}
