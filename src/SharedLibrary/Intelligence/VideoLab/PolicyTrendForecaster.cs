// ============================================================================
// PolicyTrendForecaster — Innovation 5.9c
// ============================================================================
// TWENTY-FIFTH FUSION. The FORECAST axis. Linear least-squares fit over the
// last K points of each knob trace. Surfaces slope (per-step delta) and
// projected next value. Pairs naturally with 5.9b — when oscillation is
// HIGH the forecast is unreliable; when oscillation is LOW the forecast
// drives proactive operator intervention.
//
// Math (visible):
//   slope     = (N·Σxy - Σx·Σy) / (N·Σx² - (Σx)²)
//   intercept = (Σy - slope·Σx) / N
//   nextValue = slope·N + intercept            (x for the next step is N)
//
// Pure: deterministic, no clock, no I/O.
// ============================================================================

using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record PolicyTrendForecast(
    string Knob,
    int SamplesUsed,
    double Slope,
    double Intercept,
    double LastValue,
    double ProjectedNextValue,
    double ProjectedDelta,    // ProjectedNextValue - LastValue
    bool IsTrendValid);       // false when SamplesUsed < 2 or denom is zero

public sealed record PolicyTrendPolicy(int Window = 5)
{
    public static PolicyTrendPolicy Default { get; } = new();

    public int Window { get; init; } = Window >= 2
        ? Window
        : throw new ArgumentOutOfRangeException(nameof(Window));
}

public sealed record PolicyTrendReport(
    IReadOnlyList<PolicyTrendForecast> Forecasts,
    int ValidForecastCount,
    string Reason,
    PolicyTrendPolicy AppliedPolicy);

public static class PolicyTrendForecaster
{
    private const string Ns = "VL.cog.forecast";

    public static PolicyTrendReport Forecast(
        PolicyLedgerReport ledger,
        PolicyTrendPolicy? policy = null)
    {
        if (ledger is null) throw new ArgumentNullException(nameof(ledger));
        policy ??= PolicyTrendPolicy.Default;

        var forecasts = new List<PolicyTrendForecast>(ledger.KnobTraces.Count);
        int validCount = 0;

        foreach (var trace in ledger.KnobTraces)
        {
            var steps = trace.Steps;
            int n = steps.Count;
            int take = Math.Min(policy.Window, n);
            int start = n - take;

            if (take < 2)
            {
                forecasts.Add(new PolicyTrendForecast(
                    Knob: trace.Knob, SamplesUsed: take,
                    Slope: 0, Intercept: 0,
                    LastValue: take > 0 ? steps[n - 1].Value : 0,
                    ProjectedNextValue: take > 0 ? steps[n - 1].Value : 0,
                    ProjectedDelta: 0, IsTrendValid: false));
                continue;
            }

            // Local x indices 0..take-1; values y from steps[start..n-1].
            double sumX = 0, sumY = 0, sumXY = 0, sumX2 = 0;
            for (int i = 0; i < take; i++)
            {
                double x = i;
                double y = steps[start + i].Value;
                sumX  += x;
                sumY  += y;
                sumXY += x * y;
                sumX2 += x * x;
            }
            double denom = take * sumX2 - sumX * sumX;

            if (denom == 0)
            {
                var lastFlat = steps[n - 1].Value;
                forecasts.Add(new PolicyTrendForecast(
                    Knob: trace.Knob, SamplesUsed: take,
                    Slope: 0, Intercept: lastFlat,
                    LastValue: lastFlat, ProjectedNextValue: lastFlat,
                    ProjectedDelta: 0, IsTrendValid: false));
                continue;
            }

            double slope     = (take * sumXY - sumX * sumY) / denom;
            double intercept = (sumY - slope * sumX) / take;
            double last      = steps[n - 1].Value;
            double next      = slope * take + intercept;   // x for the next step is `take`

            forecasts.Add(new PolicyTrendForecast(
                Knob: trace.Knob, SamplesUsed: take,
                Slope: slope, Intercept: intercept,
                LastValue: last, ProjectedNextValue: next,
                ProjectedDelta: next - last, IsTrendValid: true));
            validCount++;
        }

        return new PolicyTrendReport(
            Forecasts:          forecasts,
            ValidForecastCount: validCount,
            Reason:             $"{Ns} valid={validCount}/{forecasts.Count} window={policy.Window}",
            AppliedPolicy:      policy);
    }
}
