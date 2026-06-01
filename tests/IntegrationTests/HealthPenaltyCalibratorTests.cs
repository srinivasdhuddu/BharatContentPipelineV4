using System;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class HealthPenaltyCalibratorTests
{
    [Fact]
    public void Null_throws()
        => Assert.Throws<ArgumentNullException>(() => HealthPenaltyCalibrator.Calibrate(null!));

    [Fact]
    public void Too_few_samples_returns_fallback_invalid()
    {
        var r = HealthPenaltyCalibrator.Calibrate(new[] {
            new HealthCalibrationSample(1, 0, 0.1),
        });
        Assert.False(r.IsCalibrationValid);
        Assert.Same(LabHealthPolicy.Default, r.CalibratedPolicy);
    }

    [Fact]
    public void Critical_only_signal_yields_positive_critical_coefficient()
    {
        // Loss = 0.1 * critical + 0 * warn. Warn must be non-zero for some
        // samples so Sww > 0 and the system is non-singular.
        var samples = new[]
        {
            new HealthCalibrationSample(1, 1, 0.10),
            new HealthCalibrationSample(2, 1, 0.20),
            new HealthCalibrationSample(3, 1, 0.30),
            new HealthCalibrationSample(4, 1, 0.40),
        };
        var r = HealthPenaltyCalibrator.Calibrate(samples);
        Assert.True(r.IsCalibrationValid);
        Assert.True(r.CriticalCoefficient > 0.05);
        Assert.True(r.CalibratedPolicy.CriticalFindingPenalty > 0);
    }

    [Fact]
    public void Singular_system_returns_fallback_invalid()
    {
        // All-zero counts → Scc=Sww=Scw=0 → det=0.
        var samples = new[]
        {
            new HealthCalibrationSample(0, 0, 0.10),
            new HealthCalibrationSample(0, 0, 0.20),
            new HealthCalibrationSample(0, 0, 0.30),
        };
        var r = HealthPenaltyCalibrator.Calibrate(samples);
        Assert.False(r.IsCalibrationValid);
    }

    [Fact]
    public void Penalties_clamp_at_100()
    {
        var samples = new[]
        {
            new HealthCalibrationSample(1, 1, 50.0),
            new HealthCalibrationSample(2, 1, 100.0),
            new HealthCalibrationSample(3, 1, 150.0),
        };
        var r = HealthPenaltyCalibrator.Calibrate(samples);
        Assert.True(r.IsCalibrationValid);
        Assert.Equal(100, r.CalibratedPolicy.CriticalFindingPenalty);
    }

    [Fact]
    public void Reason_carries_namespace()
    {
        var r = HealthPenaltyCalibrator.Calibrate(Array.Empty<HealthCalibrationSample>());
        Assert.Contains("VL.cog.calibrate", r.Reason);
    }

    [Fact]
    public void Determinism()
    {
        var samples = new[]
        {
            new HealthCalibrationSample(1, 1, 0.10),
            new HealthCalibrationSample(2, 0, 0.15),
            new HealthCalibrationSample(0, 3, 0.05),
        };
        var a = HealthPenaltyCalibrator.Calibrate(samples);
        var b = HealthPenaltyCalibrator.Calibrate(samples);
        Assert.Equal(a.CriticalCoefficient, b.CriticalCoefficient);
        Assert.Equal(a.WarnCoefficient, b.WarnCoefficient);
    }
}
