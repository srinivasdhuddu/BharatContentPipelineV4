using System;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class BreakpointFinderTests
{
    [Fact]
    public void Find_NullProbes_Throws() =>
        Assert.Throws<ArgumentNullException>(() => BreakpointFinder.Find(null!, 0.5));

    [Fact]
    public void Find_TooFewProbes_Throws() =>
        Assert.Throws<ArgumentException>(() => BreakpointFinder.Find(new[] { new ProbePoint(0, 0) }, 0.5));

    [Fact]
    public void Find_NonMonotoneInput_Throws() =>
        Assert.Throws<ArgumentException>(() =>
            BreakpointFinder.Find(new[] { new ProbePoint(1, 0), new ProbePoint(0, 1) }, 0.5));

    [Fact]
    public void Find_IncreasingSeries_Crosses()
    {
        // Y goes 0,2,4,6 — threshold 5 crosses between (2,4) and (3,6) → x=2.5
        var probes = new[]
        {
            new ProbePoint(0, 0),
            new ProbePoint(1, 2),
            new ProbePoint(2, 4),
            new ProbePoint(3, 6),
        };
        var report = BreakpointFinder.Find(probes, 5);
        Assert.True(report.Crossed);
        Assert.Equal(2.5, report.BreakpointInput, 5);
        Assert.Equal("increasing", report.Direction);
        Assert.Contains("VL.cog.breakpoint", report.Reason);
    }

    [Fact]
    public void Find_DecreasingSeries_Crosses()
    {
        var probes = new[]
        {
            new ProbePoint(0, 10),
            new ProbePoint(1, 8),
            new ProbePoint(2, 6),
            new ProbePoint(3, 4),
        };
        var report = BreakpointFinder.Find(probes, 7);
        Assert.True(report.Crossed);
        Assert.Equal(1.5, report.BreakpointInput, 5);
        Assert.Equal("decreasing", report.Direction);
    }

    [Fact]
    public void Find_ThresholdAboveRange_NotCrossed()
    {
        var probes = new[]
        {
            new ProbePoint(0, 0),
            new ProbePoint(1, 2),
            new ProbePoint(2, 4),
        };
        var report = BreakpointFinder.Find(probes, 100);
        Assert.False(report.Crossed);
    }

    [Fact]
    public void Find_ThresholdBelowRange_NotCrossed()
    {
        var probes = new[]
        {
            new ProbePoint(0, 10),
            new ProbePoint(1, 12),
        };
        var report = BreakpointFinder.Find(probes, 0);
        Assert.False(report.Crossed);
    }

    [Fact]
    public void Find_ExactProbeMatch_ReturnsThatX()
    {
        var probes = new[]
        {
            new ProbePoint(0, 0),
            new ProbePoint(1, 5),
            new ProbePoint(2, 10),
        };
        var report = BreakpointFinder.Find(probes, 5);
        Assert.True(report.Crossed);
        Assert.Equal(1.0, report.BreakpointInput, 5);
    }

    [Fact]
    public void Find_LinearInterpolation_Math()
    {
        // (0,0)->(1,10): threshold 7 → x = 0.7
        var probes = new[] { new ProbePoint(0, 0), new ProbePoint(1, 10) };
        var report = BreakpointFinder.Find(probes, 7);
        Assert.Equal(0.7, report.BreakpointInput, 5);
    }

    [Fact]
    public void Find_FirstCrossingReturned()
    {
        var probes = new[]
        {
            new ProbePoint(0, 0),
            new ProbePoint(1, 6),  // first cross at threshold 5 between (0,1)
            new ProbePoint(2, 4),  // (decreases — but since y[last]=4 vs y[0]=0, increasing direction; ignored)
            new ProbePoint(3, 8),
        };
        var report = BreakpointFinder.Find(probes, 5);
        Assert.True(report.Crossed);
        Assert.True(report.BreakpointInput < 1);
    }
}
