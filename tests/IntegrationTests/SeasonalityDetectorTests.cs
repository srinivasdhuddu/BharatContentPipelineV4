using System;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class SeasonalityDetectorTests
{
    [Fact]
    public void Detect_Null_Throws() =>
        Assert.Throws<ArgumentNullException>(() => SeasonalityDetector.Detect(null!, 7));

    [Fact]
    public void Detect_InvalidPeriod_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => SeasonalityDetector.Detect(new[] { 1.0 }, 1));

    [Fact]
    public void Detect_Empty_ZeroStrength()
    {
        var report = SeasonalityDetector.Detect(Array.Empty<double>(), 7);
        Assert.Equal(0, report.Strength);
        Assert.Contains("VL.cog.season", report.Reason);
    }

    [Fact]
    public void Detect_ConstantSeries_ZeroStrength()
    {
        var report = SeasonalityDetector.Detect(new[] { 5.0, 5.0, 5.0, 5.0, 5.0, 5.0 }, 3);
        Assert.Equal(0.0, report.Strength, 5);
    }

    [Fact]
    public void Detect_StrongSeasonality_HighStrength()
    {
        // period 2, alternating 0/10 → phase means 0 and 10
        var report = SeasonalityDetector.Detect(new[] { 0.0, 10.0, 0.0, 10.0, 0.0, 10.0 }, 2);
        Assert.True(report.Strength > 0.9);
        Assert.Equal(1, report.PeakPhase);
        Assert.Equal(0, report.TroughPhase);
    }

    [Fact]
    public void Detect_PhaseMeansLengthEqualsPeriod()
    {
        var report = SeasonalityDetector.Detect(new[] { 1.0, 2.0, 3.0, 4.0 }, 4);
        Assert.Equal(4, report.PhaseMeans.Count);
    }

    [Fact]
    public void Detect_PartialPeriod_StillComputes()
    {
        var report = SeasonalityDetector.Detect(new[] { 1.0, 2.0, 3.0 }, 2);
        Assert.Equal(2, report.PhaseMeans.Count);
    }

    [Fact]
    public void Detect_PeakAndTroughDetected()
    {
        var report = SeasonalityDetector.Detect(new[] { 1.0, 5.0, 9.0, 1.0, 5.0, 9.0 }, 3);
        Assert.Equal(2, report.PeakPhase);
        Assert.Equal(0, report.TroughPhase);
    }
}
