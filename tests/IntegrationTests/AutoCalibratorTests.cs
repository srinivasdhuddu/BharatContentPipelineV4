using System;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class AutoCalibratorTests
{
    [Fact]
    public void Fit_Null_Throws() =>
        Assert.Throws<ArgumentNullException>(() => AutoCalibrator.Fit(null!, 0));

    [Fact]
    public void Fit_TooFew_Throws() =>
        Assert.Throws<ArgumentException>(() => AutoCalibrator.Fit(new[] { new CalibrationSample(0, 0) }, 0));

    [Fact]
    public void Fit_NonMonotoneX_Throws()
    {
        var samples = new[] { new CalibrationSample(1, 0), new CalibrationSample(0, 1) };
        Assert.Throws<ArgumentException>(() => AutoCalibrator.Fit(samples, 0));
    }

    [Fact]
    public void Fit_NonMonotoneY_Throws()
    {
        var samples = new[]
        {
            new CalibrationSample(0, 0),
            new CalibrationSample(1, 5),
            new CalibrationSample(2, 1),
        };
        Assert.Throws<ArgumentException>(() => AutoCalibrator.Fit(samples, 0));
    }

    [Fact]
    public void Fit_LinearIncreasing_FindsX()
    {
        // y = x; target 7.5 → x ≈ 7.5
        var samples = new[]
        {
            new CalibrationSample(0, 0),
            new CalibrationSample(5, 5),
            new CalibrationSample(10, 10),
        };
        var report = AutoCalibrator.Fit(samples, 7.5);
        Assert.True(report.Converged);
        Assert.Equal(7.5, report.FittedX, 4);
        Assert.Equal("increasing", report.Direction);
    }

    [Fact]
    public void Fit_DecreasingSeries_FindsX()
    {
        // y = -x + 10
        var samples = new[]
        {
            new CalibrationSample(0, 10),
            new CalibrationSample(5, 5),
            new CalibrationSample(10, 0),
        };
        var report = AutoCalibrator.Fit(samples, 7);
        Assert.True(report.Converged);
        Assert.Equal(3.0, report.FittedX, 4);
        Assert.Equal("decreasing", report.Direction);
    }

    [Fact]
    public void Fit_TargetOutsideRange_NotConverged()
    {
        var samples = new[]
        {
            new CalibrationSample(0, 0),
            new CalibrationSample(1, 1),
        };
        var report = AutoCalibrator.Fit(samples, 100);
        Assert.False(report.Converged);
        Assert.Contains("VL.cog.autocalibrate", report.Reason);
    }

    [Fact]
    public void Fit_TargetAtEndpoint_Converges()
    {
        var samples = new[]
        {
            new CalibrationSample(0, 0),
            new CalibrationSample(10, 10),
        };
        var report = AutoCalibrator.Fit(samples, 0);
        Assert.True(report.Converged);
        Assert.Equal(0, report.FittedX, 5);
    }

    [Fact]
    public void Fit_BadTolerance_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            AutoCalibrator.Fit(new[] { new CalibrationSample(0, 0), new CalibrationSample(1, 1) }, 0.5, 0));

    [Fact]
    public void Fit_ResidualSmall()
    {
        var samples = new[]
        {
            new CalibrationSample(0, 0),
            new CalibrationSample(10, 100),
        };
        var report = AutoCalibrator.Fit(samples, 42, 1e-9);
        Assert.True(Math.Abs(report.Residual) < 1e-6);
    }
}
