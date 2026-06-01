// ============================================================================
// TrendForecaster — Innovation 5.9ag
// ============================================================================
// 55TH FUSION. The TREND-FORECAST axis. Given an ordered series of
// observations and a horizon H, produce two forecasts:
//   - EMA: exponential moving average with smoothing α (Default 0.3)
//   - Linear: ordinary least-squares slope/intercept on (i, value)
// then project H steps ahead from the last observation index.
//
// Pure: no I/O, no clock, no DI.
//
// Discipline: §I-2 pure projection · §I-3 math visible · §K rule #5.
// ============================================================================

using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record ForecastPolicy(double EmaAlpha = 0.3, int Horizon = 1)
{
    public double EmaAlpha { get; init; } = EmaAlpha is > 0 and <= 1
        ? EmaAlpha : throw new ArgumentOutOfRangeException(nameof(EmaAlpha));

    public int Horizon { get; init; } = Horizon >= 1
        ? Horizon : throw new ArgumentOutOfRangeException(nameof(Horizon));

    public static ForecastPolicy Default { get; } = new();
}

public sealed record ForecastReport(
    int ObservationCount,
    double EmaForecast,
    double LinearSlope,
    double LinearIntercept,
    double LinearForecast,
    string Reason,
    ForecastPolicy AppliedPolicy);

public static class TrendForecaster
{
    private const string Ns = "VL.cog.trend";

    public static ForecastReport Forecast(IReadOnlyList<double> observations, ForecastPolicy? policy = null)
    {
        ArgumentNullException.ThrowIfNull(observations);
        var p = policy ?? ForecastPolicy.Default;

        int n = observations.Count;
        if (n == 0)
        {
            return new ForecastReport(0, 0, 0, 0, 0,
                $"{Ns}: empty series; horizon={p.Horizon}.", p);
        }

        // EMA
        double ema = observations[0];
        for (int i = 1; i < n; i++)
        {
            if (double.IsNaN(observations[i])) throw new ArgumentException("NaN observation.", nameof(observations));
            ema = p.EmaAlpha * observations[i] + (1 - p.EmaAlpha) * ema;
        }

        // Linear regression on (i, y)
        double sx = 0, sy = 0, sxx = 0, sxy = 0;
        for (int i = 0; i < n; i++)
        {
            double x = i;
            double y = observations[i];
            sx += x; sy += y; sxx += x * x; sxy += x * y;
        }
        double denom = n * sxx - sx * sx;
        double slope = denom == 0 ? 0 : (n * sxy - sx * sy) / denom;
        double intercept = (sy - slope * sx) / n;
        double linearForecast = intercept + slope * (n - 1 + p.Horizon);

        return new ForecastReport(
            ObservationCount: n,
            EmaForecast: ema,
            LinearSlope: slope,
            LinearIntercept: intercept,
            LinearForecast: linearForecast,
            Reason: $"{Ns}: n={n}, α={p.EmaAlpha:0.000}, h={p.Horizon}; ema={ema:0.000}, linear={linearForecast:0.000}, slope={slope:0.000}.",
            AppliedPolicy: p);
    }
}
