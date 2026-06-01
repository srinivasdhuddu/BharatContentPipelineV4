using System;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class FailureModeEnumeratorTests
{
    [Fact]
    public void Enumerate_Null_Throws() =>
        Assert.Throws<ArgumentNullException>(() => FailureModeEnumerator.Enumerate(null!));

    [Fact]
    public void Mode_BadSeverity_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new FailureMode("m", 0, 5, 5));

    [Fact]
    public void Mode_BadOccurrence_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new FailureMode("m", 5, 11, 5));

    [Fact]
    public void Mode_BadDetection_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new FailureMode("m", 5, 5, 0));

    [Fact]
    public void Enumerate_BadThreshold_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => FailureModeEnumerator.Enumerate(new[] { new FailureMode("m", 1, 1, 1) }, -1));

    [Fact]
    public void Enumerate_Empty_NoTop()
    {
        var report = FailureModeEnumerator.Enumerate(Array.Empty<FailureMode>());
        Assert.Equal(0, report.ModeCount);
        Assert.Null(report.TopMode);
        Assert.Contains("VL.cog.failuremode", report.Reason);
    }

    [Fact]
    public void Enumerate_RpnComputed()
    {
        var report = FailureModeEnumerator.Enumerate(new[]
        {
            new FailureMode("a", 5, 4, 3),  // 60
            new FailureMode("b", 10, 10, 10), // 1000
        });
        Assert.Equal("b", report.TopMode);
        Assert.Equal(1000, report.TopRpn);
    }

    [Fact]
    public void Enumerate_RanksAssigned()
    {
        var report = FailureModeEnumerator.Enumerate(new[]
        {
            new FailureMode("low", 1, 1, 1),
            new FailureMode("hi", 10, 10, 10),
        });
        Assert.Equal(1, report.Rows[0].Rank);
        Assert.Equal(2, report.Rows[1].Rank);
        Assert.Equal("hi", report.Rows[0].Mode);
    }

    [Fact]
    public void Enumerate_AboveThresholdCount()
    {
        var report = FailureModeEnumerator.Enumerate(new[]
        {
            new FailureMode("a", 1, 1, 1),     // 1
            new FailureMode("b", 10, 10, 10),  // 1000
            new FailureMode("c", 5, 5, 5),     // 125
        }, threshold: 100);
        Assert.Equal(2, report.AboveThresholdCount);
    }

    [Fact]
    public void Enumerate_MedianComputed()
    {
        var report = FailureModeEnumerator.Enumerate(new[]
        {
            new FailureMode("a", 1, 1, 1),  // 1
            new FailureMode("b", 2, 2, 2),  // 8
            new FailureMode("c", 3, 3, 3),  // 27
        });
        Assert.Equal(8, report.MedianRpn, 5);
    }
}
