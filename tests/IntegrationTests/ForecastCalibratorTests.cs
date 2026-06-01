using System;
using System.Collections.Generic;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class ForecastCalibratorTests
{
    private static List<ForecastObservation> Perfect() => new()
    {
        new ForecastObservation(1, 1),
        new ForecastObservation(2, 2),
        new ForecastObservation(3, 3),
        new ForecastObservation(4, 4),
    };

    private static List<ForecastObservation> Biased() => new()
    {
        new ForecastObservation(1, 3),
        new ForecastObservation(2, 4),
        new ForecastObservation(3, 5),
        new ForecastObservation(4, 6),
    };

    [Fact]
    public void Calibrate_PerfectHasZeroErrors()
    {
        var r = ForecastCalibrator.Calibrate(Perfect());
        Assert.Equal(0, r.Bias, 6);
        Assert.Equal(0, r.Mae, 6);
        Assert.Equal(0, r.Rmse, 6);
        Assert.Equal(1.0, r.R2, 6);
    }

    [Fact]
    public void Calibrate_BiasIsMeanResidual()
    {
        var r = ForecastCalibrator.Calibrate(Biased());
        Assert.Equal(2, r.Bias, 6);
    }

    [Fact]
    public void Calibrate_PerfectScaleAndOffset()
    {
        var r = ForecastCalibrator.Calibrate(Perfect());
        Assert.Equal(1.0, r.Scale, 6);
        Assert.Equal(0.0, r.Offset, 6);
    }

    [Fact]
    public void Calibrate_OffsetCapturesShift()
    {
        var r = ForecastCalibrator.Calibrate(Biased());
        Assert.Equal(1.0, r.Scale, 6);
        Assert.Equal(2.0, r.Offset, 6);
    }

    [Fact]
    public void Calibrate_RmseIsRootMeanSquare()
    {
        var r = ForecastCalibrator.Calibrate(Biased());
        Assert.Equal(2.0, r.Rmse, 6);
    }

    [Fact]
    public void Calibrate_MaeIsMeanAbs()
    {
        var r = ForecastCalibrator.Calibrate(Biased());
        Assert.Equal(2.0, r.Mae, 6);
    }

    [Fact]
    public void Calibrate_ConstantPredictionDoesNotDivideByZero()
    {
        var obs = new[]
        {
            new ForecastObservation(5, 4),
            new ForecastObservation(5, 6),
            new ForecastObservation(5, 5),
        };
        var r = ForecastCalibrator.Calibrate(obs);
        Assert.Equal(1.0, r.Scale, 6);
        Assert.Equal(0.0, r.Offset, 6); // meanA - meanP = 5 - 5 = 0
    }

    [Fact]
    public void Calibrate_ReasonContainsNamespace()
    {
        var r = ForecastCalibrator.Calibrate(Perfect());
        Assert.Contains("VL.cog.calibrate", r.Reason);
    }

    [Fact]
    public void Calibrate_RejectsFewerThanTwo()
    {
        Assert.Throws<ArgumentException>(() =>
            ForecastCalibrator.Calibrate(new[] { new ForecastObservation(1, 1) }));
    }

    [Fact]
    public void Observation_RejectsNonFinite()
    {
        Assert.Throws<ArgumentException>(() => new ForecastObservation(double.NaN, 1));
    }
}
