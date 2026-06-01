// ============================================================================
// BudgetForecaster — Innovation 5.9s
// ============================================================================
// 41ST FUSION. The FORECASTING axis. Given a series of historical daily
// spend samples (in ms) and a horizon, project the next-N-day spend via
// least-squares linear regression and report the projected cumulative
// spend plus whether a supplied budgetMs is at risk of being breached
// inside the horizon.
//
// y = a + b*x where x is the day index 0..n-1.
// b = (n*Σxy - Σx*Σy) / (n*Σx² - (Σx)²)
// a = (Σy - b*Σx) / n
//
// Pure: no I/O, no clock, no DI.
//
// Discipline: §I-2 pure projection · §I-3 math visible · §K rule #5.
// ============================================================================

using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record BudgetForecastReport(
    double Slope,
    double Intercept,
    long ProjectedHorizonSpendMs,
    int HorizonDays,
    int SampleCount,
    bool IsForecastValid,
    bool BudgetAtRisk,
    long BudgetMs,
    string Reason);

public static class BudgetForecaster
{
    private const string Ns = "VL.cog.budget-forecast";

    public static BudgetForecastReport Forecast(
        IReadOnlyList<long> dailySpendMs,
        int horizonDays,
        long budgetMs = long.MaxValue)
    {
        ArgumentNullException.ThrowIfNull(dailySpendMs);
        if (horizonDays < 1) throw new ArgumentOutOfRangeException(nameof(horizonDays));
        if (budgetMs < 0) throw new ArgumentOutOfRangeException(nameof(budgetMs));

        var n = dailySpendMs.Count;
        if (n < 2)
        {
            return new BudgetForecastReport(
                Slope: 0, Intercept: 0,
                ProjectedHorizonSpendMs: 0,
                HorizonDays: horizonDays,
                SampleCount: n,
                IsForecastValid: false,
                BudgetAtRisk: false,
                BudgetMs: budgetMs,
                Reason: $"{Ns}: need >=2 samples; got {n}.");
        }

        double sumX = 0, sumY = 0, sumXY = 0, sumXX = 0;
        for (int i = 0; i < n; i++)
        {
            var v = dailySpendMs[i];
            if (v < 0) throw new ArgumentOutOfRangeException(nameof(dailySpendMs));
            sumX += i;
            sumY += v;
            sumXY += (double)i * v;
            sumXX += (double)i * i;
        }

        var denom = n * sumXX - sumX * sumX;
        if (Math.Abs(denom) < 1e-9)
        {
            return new BudgetForecastReport(
                Slope: 0, Intercept: 0,
                ProjectedHorizonSpendMs: 0,
                HorizonDays: horizonDays,
                SampleCount: n,
                IsForecastValid: false,
                BudgetAtRisk: false,
                BudgetMs: budgetMs,
                Reason: $"{Ns}: singular regression; denom={denom:0.000}.");
        }

        var slope = (n * sumXY - sumX * sumY) / denom;
        var intercept = (sumY - slope * sumX) / n;

        // Project: sum of predicted values for x = n .. n + horizonDays - 1.
        double cumulative = 0;
        for (int k = 0; k < horizonDays; k++)
        {
            var predicted = intercept + slope * (n + k);
            if (predicted < 0) predicted = 0;
            cumulative += predicted;
        }
        var projected = (long)Math.Round(cumulative);
        var atRisk = projected > budgetMs;

        return new BudgetForecastReport(
            Slope: slope,
            Intercept: intercept,
            ProjectedHorizonSpendMs: projected,
            HorizonDays: horizonDays,
            SampleCount: n,
            IsForecastValid: true,
            BudgetAtRisk: atRisk,
            BudgetMs: budgetMs,
            Reason: $"{Ns}: slope={slope:0.000}, projected={projected}ms over {horizonDays}d, at-risk={atRisk}.");
    }
}
