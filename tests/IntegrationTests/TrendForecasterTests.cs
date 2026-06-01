using System;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class TrendForecasterTests
{
    [Fact]
    public void Forecast_Null_Throws() =>
        Assert.Throws<ArgumentNullException>(() => TrendForecaster.Forecast(null!));

    [Fact]
    public void Policy_InvalidAlpha_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new ForecastPolicy(EmaAlpha: 0));

    [Fact]
    public void Policy_InvalidHorizon_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new ForecastPolicy(Horizon: 0));

    [Fact]
    public void Forecast_Empty_Yields_Zero()
    {
        var report = TrendForecaster.Forecast(Array.Empty<double>());
        Assert.Equal(0, report.ObservationCount);
        Assert.Equal(0, report.EmaForecast);
        Assert.Contains("VL.cog.trend", report.Reason);
    }

    [Fact]
    public void Forecast_ConstantSeries_FlatLinear()
    {
        var report = TrendForecaster.Forecast(new[] { 5.0, 5.0, 5.0, 5.0 });
        Assert.Equal(0.0, report.LinearSlope, 5);
        Assert.Equal(5.0, report.LinearForecast, 5);
        Assert.Equal(5.0, report.EmaForecast, 5);
    }

    [Fact]
    public void Forecast_LinearSeries_RecoversSlope()
    {
        // y = 2x + 1 ⇒ slope=2, intercept=1
        var report = TrendForecaster.Forecast(new[] { 1.0, 3.0, 5.0, 7.0, 9.0 });
        Assert.Equal(2.0, report.LinearSlope, 5);
        Assert.Equal(1.0, report.LinearIntercept, 5);
        // last index 4, h=1 ⇒ 1 + 2*5 = 11
        Assert.Equal(11.0, report.LinearForecast, 5);
    }

    [Fact]
    public void Forecast_RespectsHorizon()
    {
        var report = TrendForecaster.Forecast(
            new[] { 0.0, 1.0, 2.0, 3.0 },
            new ForecastPolicy(EmaAlpha: 0.5, Horizon: 3));
        // last idx 3, +3 → idx 6 ⇒ 0 + 1*6 = 6
        Assert.Equal(6.0, report.LinearForecast, 5);
    }

    [Fact]
    public void Forecast_SinglePoint_ZeroSlope()
    {
        var report = TrendForecaster.Forecast(new[] { 42.0 });
        Assert.Equal(0.0, report.LinearSlope);
        Assert.Equal(42.0, report.EmaForecast);
    }

    [Fact]
    public void Forecast_Deterministic()
    {
        var s = new[] { 1.0, 2.0, 3.0 };
        var a = TrendForecaster.Forecast(s);
        var b = TrendForecaster.Forecast(s);
        Assert.Equal(a.EmaForecast, b.EmaForecast);
        Assert.Equal(a.LinearForecast, b.LinearForecast);
    }
}
