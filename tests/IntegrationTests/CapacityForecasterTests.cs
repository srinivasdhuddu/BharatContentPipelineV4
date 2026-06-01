using System;
using System.Collections.Generic;
using System.Linq;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class CapacityForecasterTests
{
    private static List<CapacityObservation> Linear() => new()
    {
        new CapacityObservation(0, 10),
        new CapacityObservation(1, 20),
        new CapacityObservation(2, 30),
        new CapacityObservation(3, 40),
    };

    [Fact]
    public void Forecast_FitsSlopeAndIntercept()
    {
        var r = CapacityForecaster.Forecast(Linear(), new double[] { 4, 5 }, cap: 1000);
        Assert.Equal(10.0, r.Slope, 6);
        Assert.Equal(10.0, r.Intercept, 6);
        Assert.Equal(4, r.ObservationCount);
    }

    [Fact]
    public void Forecast_ProjectsAndCaps()
    {
        var r = CapacityForecaster.Forecast(Linear(), new double[] { 4, 9, 10 }, cap: 90);
        Assert.Equal(50, r.Points[0].Projected, 6);
        Assert.False(r.Points[0].Saturated);
        Assert.True(r.Points[1].Saturated);
        Assert.Equal(90, r.Points[1].Capped, 6);
        Assert.Equal(2, r.SaturatedCount);
        Assert.Equal(9, r.FirstSaturationT, 6);
    }

    [Fact]
    public void Forecast_ClampsNegativeProjectionToZero()
    {
        var obs = new[]
        {
            new CapacityObservation(0, 50),
            new CapacityObservation(1, 40),
            new CapacityObservation(2, 30),
        };
        var r = CapacityForecaster.Forecast(obs, new double[] { 10 }, cap: 100);
        Assert.Equal(0, r.Points[0].Projected, 6);
    }

    [Fact]
    public void Forecast_ReasonContainsNamespace()
    {
        var r = CapacityForecaster.Forecast(Linear(), new double[] { 4 }, cap: 100);
        Assert.Contains("VL.cog.capacity", r.Reason);
    }

    [Fact]
    public void Forecast_FirstSaturationNoneWhenAllBelowCap()
    {
        var r = CapacityForecaster.Forecast(Linear(), new double[] { 4, 5 }, cap: 1000);
        Assert.Equal(0, r.SaturatedCount);
        Assert.True(double.IsNaN(r.FirstSaturationT));
        Assert.Contains("firstSatT=none", r.Reason);
    }

    [Fact]
    public void Forecast_RejectsFewerThanTwoObservations()
    {
        Assert.Throws<ArgumentException>(() =>
            CapacityForecaster.Forecast(new[] { new CapacityObservation(0, 1) }, new double[] { 1 }, cap: 10));
    }

    [Fact]
    public void Forecast_RejectsConstantT()
    {
        var obs = new[] { new CapacityObservation(1, 10), new CapacityObservation(1, 20) };
        Assert.Throws<ArgumentException>(() =>
            CapacityForecaster.Forecast(obs, new double[] { 2 }, cap: 100));
    }

    [Fact]
    public void Forecast_RejectsNonPositiveCap()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            CapacityForecaster.Forecast(Linear(), new double[] { 4 }, cap: 0));
    }

    [Fact]
    public void Observation_RejectsNegativeDemand()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new CapacityObservation(0, -1));
    }

    [Fact]
    public void Forecast_PointsCountMatchesHorizon()
    {
        var r = CapacityForecaster.Forecast(Linear(), new double[] { 4, 5, 6 }, cap: 1000);
        Assert.Equal(3, r.Points.Count);
    }
}
