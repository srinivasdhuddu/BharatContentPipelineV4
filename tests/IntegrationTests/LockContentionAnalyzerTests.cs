using System;
using System.Linq;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class LockContentionAnalyzerTests
{
    [Fact]
    public void Analyze_AggregatesPerResource()
    {
        var events = new[]
        {
            new LockEvent("R1", "t1", 10, 5),
            new LockEvent("R1", "t2", 20, 5),
            new LockEvent("R2", "t1", 1, 100),
        };

        var r = LockContentionAnalyzer.Analyze(events);

        Assert.Equal(3, r.EventCount);
        Assert.Equal(2, r.ResourceCount);
        var r1 = r.Rows.Single(x => x.Resource == "R1");
        Assert.Equal(30, r1.TotalWaitMs);
        Assert.Equal(10, r1.TotalHoldMs);
        Assert.Equal(15, r1.MeanWaitMs);
    }

    [Fact]
    public void Analyze_HottestByTotalWait()
    {
        var events = new[]
        {
            new LockEvent("low", "t", 1, 100),
            new LockEvent("high", "t", 50, 1),
        };

        var r = LockContentionAnalyzer.Analyze(events);

        Assert.Equal("high", r.HottestResource);
        Assert.Contains("VL.cog.lockcontention", r.Reason);
    }

    [Fact]
    public void Analyze_RatioWaitOverHold()
    {
        var events = new[] { new LockEvent("R", "t", 30, 10) };
        var r = LockContentionAnalyzer.Analyze(events);
        Assert.Equal(3.0, r.Rows[0].WaitToHoldRatio, 6);
    }

    [Fact]
    public void Analyze_ZeroHoldNonZeroWait_RatioInfinite()
    {
        var events = new[] { new LockEvent("R", "t", 5, 0) };
        var r = LockContentionAnalyzer.Analyze(events);
        Assert.True(double.IsPositiveInfinity(r.Rows[0].WaitToHoldRatio));
    }

    [Fact]
    public void Analyze_SortedByDescendingWait_StableTie()
    {
        var events = new[]
        {
            new LockEvent("b", "t", 10, 1),
            new LockEvent("a", "t", 10, 1),
        };
        var r = LockContentionAnalyzer.Analyze(events);
        Assert.Equal("a", r.Rows[0].Resource); // tie broken alphabetically
    }

    [Fact]
    public void Analyze_TotalsMatch()
    {
        var events = new[]
        {
            new LockEvent("R", "t", 10, 5),
            new LockEvent("R", "t", 20, 7),
        };
        var r = LockContentionAnalyzer.Analyze(events);
        Assert.Equal(30, r.TotalWaitMs);
        Assert.Equal(12, r.TotalHoldMs);
    }

    [Fact]
    public void Analyze_AcquisitionsCounted()
    {
        var events = Enumerable.Range(0, 5).Select(i => new LockEvent("R", "t", 1, 1)).ToArray();
        var r = LockContentionAnalyzer.Analyze(events);
        Assert.Equal(5, r.Rows[0].Acquisitions);
    }

    [Fact]
    public void Analyze_EmptyEvents_Throws()
    {
        Assert.Throws<ArgumentException>(() => LockContentionAnalyzer.Analyze(Array.Empty<LockEvent>()));
    }

    [Fact]
    public void Analyze_NullEvents_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => LockContentionAnalyzer.Analyze(null!));
    }

    [Fact]
    public void Analyze_NegativeWait_RecordRejects()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new LockEvent("R", "t", -1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new LockEvent("R", "t", 1, -1));
    }
}
