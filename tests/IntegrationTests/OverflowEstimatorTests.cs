using System;
using System.Collections.Generic;
using System.Linq;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class OverflowEstimatorTests
{
    private static List<OverflowInterval> Intervals() => new()
    {
        new OverflowInterval("a", demand: 10, capacity: 20, duration: 1),
        new OverflowInterval("b", demand: 30, capacity: 20, duration: 2),
        new OverflowInterval("c", demand: 25, capacity: 20, duration: 4),
    };

    [Fact]
    public void Estimate_VolumeIsExcessTimesDuration()
    {
        var r = OverflowEstimator.Estimate(Intervals());
        Assert.Equal(0, r.Rows[0].Volume, 6);
        Assert.Equal(20, r.Rows[1].Volume, 6); // (30-20)*2
        Assert.Equal(20, r.Rows[2].Volume, 6); // (25-20)*4
        Assert.Equal(40, r.TotalVolume, 6);
    }

    [Fact]
    public void Estimate_OverflowingCount()
    {
        var r = OverflowEstimator.Estimate(Intervals());
        Assert.Equal(2, r.OverflowingCount);
        Assert.False(r.Rows[0].Overflowing);
        Assert.True(r.Rows[1].Overflowing);
    }

    [Fact]
    public void Estimate_TotalAndOverflowDuration()
    {
        var r = OverflowEstimator.Estimate(Intervals());
        Assert.Equal(7, r.TotalDuration, 6);
        Assert.Equal(6, r.OverflowDuration, 6);
    }

    [Fact]
    public void Estimate_DutyCycleIsOverflowOverTotal()
    {
        var r = OverflowEstimator.Estimate(Intervals());
        Assert.Equal(6.0 / 7.0, r.DutyCycle, 6);
    }

    [Fact]
    public void Estimate_PeakExcess()
    {
        var r = OverflowEstimator.Estimate(Intervals());
        Assert.Equal(10, r.PeakExcess, 6);
    }

    [Fact]
    public void Estimate_NoOverflowYieldsZeroVolume()
    {
        var r = OverflowEstimator.Estimate(new[]
        {
            new OverflowInterval("a", 5, 10, 1),
            new OverflowInterval("b", 8, 10, 1),
        });
        Assert.Equal(0, r.OverflowingCount);
        Assert.Equal(0, r.TotalVolume, 6);
        Assert.Equal(0, r.PeakExcess, 6);
        Assert.Equal(0, r.DutyCycle, 6);
    }

    [Fact]
    public void Estimate_ReasonContainsNamespace()
    {
        var r = OverflowEstimator.Estimate(Intervals());
        Assert.Contains("VL.cog.overflow", r.Reason);
    }

    [Fact]
    public void Estimate_RejectsEmpty()
    {
        Assert.Throws<ArgumentException>(() =>
            OverflowEstimator.Estimate(Array.Empty<OverflowInterval>()));
    }

    [Fact]
    public void Interval_RejectsNonPositiveDuration()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new OverflowInterval("x", 1, 1, 0));
    }

    [Fact]
    public void Interval_RejectsNegativeCapacity()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new OverflowInterval("x", 1, -1, 1));
    }
}
