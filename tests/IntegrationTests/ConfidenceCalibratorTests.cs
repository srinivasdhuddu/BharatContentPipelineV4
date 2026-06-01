using System;
using System.Linq;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class ConfidenceCalibratorTests
{
    [Fact]
    public void Calibrate_Null_Throws() =>
        Assert.Throws<ArgumentNullException>(() => ConfidenceCalibrator.Calibrate(null!));

    [Fact]
    public void Calibrate_BadBinCount_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => ConfidenceCalibrator.Calibrate(Array.Empty<CalibrationProbe>(), 0));

    [Fact]
    public void Probe_PredOutOfRange_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new CalibrationProbe(1.5, 1));

    [Fact]
    public void Probe_BadObserved_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new CalibrationProbe(0.5, 2));

    [Fact]
    public void Calibrate_Empty_ZeroEce()
    {
        var report = ConfidenceCalibrator.Calibrate(Array.Empty<CalibrationProbe>());
        Assert.Equal(0, report.ExpectedCalibrationError);
        Assert.Empty(report.Bins);
        Assert.Contains("VL.cog.calibrate", report.Reason);
    }

    [Fact]
    public void Calibrate_PerfectMatch_ZeroEce()
    {
        var probes = new[]
        {
            new CalibrationProbe(0.0, 0),
            new CalibrationProbe(0.0, 0),
            new CalibrationProbe(1.0, 1),
            new CalibrationProbe(1.0, 1),
        };
        var report = ConfidenceCalibrator.Calibrate(probes, 10);
        Assert.Equal(0, report.ExpectedCalibrationError, 5);
    }

    [Fact]
    public void Calibrate_OverConfident_NonZeroEce()
    {
        var probes = new[]
        {
            new CalibrationProbe(0.9, 0),
            new CalibrationProbe(0.9, 0),
            new CalibrationProbe(0.9, 1),
        };
        var report = ConfidenceCalibrator.Calibrate(probes, 10);
        Assert.True(report.ExpectedCalibrationError > 0);
    }

    [Fact]
    public void Calibrate_BinPlacement()
    {
        var probes = new[]
        {
            new CalibrationProbe(0.05, 0),
            new CalibrationProbe(0.95, 1),
        };
        var report = ConfidenceCalibrator.Calibrate(probes, 10);
        Assert.Equal(2, report.BinCount);
        Assert.Contains(report.Bins, b => b.Index == 0);
        Assert.Contains(report.Bins, b => b.Index == 9);
    }

    [Fact]
    public void Calibrate_ExactlyOne_GoesToLastBin()
    {
        var probes = new[] { new CalibrationProbe(1.0, 1) };
        var report = ConfidenceCalibrator.Calibrate(probes, 5);
        Assert.Equal(4, report.Bins[0].Index);
    }

    [Fact]
    public void Calibrate_MeanPredObsComputed()
    {
        var probes = new[]
        {
            new CalibrationProbe(0.2, 0),
            new CalibrationProbe(0.8, 1),
        };
        var report = ConfidenceCalibrator.Calibrate(probes, 10);
        Assert.Equal(0.5, report.MeanPredicted, 5);
        Assert.Equal(0.5, report.MeanObserved, 5);
    }
}
