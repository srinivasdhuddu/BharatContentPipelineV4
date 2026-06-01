using System;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class DriftDetectorTests
{
    [Fact]
    public void Detect_NullBaseline_Throws() =>
        Assert.Throws<ArgumentNullException>(() => DriftDetector.Detect(null!, new long[] { 1 }));

    [Fact]
    public void Detect_NullCurrent_Throws() =>
        Assert.Throws<ArgumentNullException>(() => DriftDetector.Detect(new long[] { 1 }, null!));

    [Fact]
    public void Detect_LengthMismatch_Throws() =>
        Assert.Throws<ArgumentException>(() => DriftDetector.Detect(new long[] { 1 }, new long[] { 1, 2 }));

    [Fact]
    public void Detect_NegativeBucket_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => DriftDetector.Detect(new long[] { -1 }, new long[] { 1 }));

    [Fact]
    public void Detect_IdenticalDistributions_ZeroPsi()
    {
        var report = DriftDetector.Detect(new long[] { 10, 20, 30 }, new long[] { 10, 20, 30 });
        Assert.Equal(0.0, report.Psi, 5);
        Assert.Equal(DriftBand.None, report.Band);
        Assert.Contains("VL.cog.drift", report.Reason);
    }

    [Fact]
    public void Detect_ScaledDistribution_ZeroPsi()
    {
        // Same shape, different totals → PSI ≈ 0
        var report = DriftDetector.Detect(new long[] { 10, 20, 30 }, new long[] { 100, 200, 300 });
        Assert.Equal(0.0, report.Psi, 5);
    }

    [Fact]
    public void Detect_Significant_Drift()
    {
        var report = DriftDetector.Detect(new long[] { 90, 10 }, new long[] { 10, 90 });
        Assert.True(report.Psi > 0.25);
        Assert.Equal(DriftBand.Significant, report.Band);
    }

    [Fact]
    public void Detect_EmptyTotals_ZeroPsi()
    {
        var report = DriftDetector.Detect(new long[] { 0, 0 }, new long[] { 0, 0 });
        Assert.Equal(0.0, report.Psi);
        Assert.Equal(DriftBand.None, report.Band);
    }

    [Fact]
    public void Detect_BandsAcrossThresholds()
    {
        // tiny drift → None band
        var none = DriftDetector.Detect(new long[] { 50, 50 }, new long[] { 51, 49 });
        Assert.Equal(DriftBand.None, none.Band);
    }
}
