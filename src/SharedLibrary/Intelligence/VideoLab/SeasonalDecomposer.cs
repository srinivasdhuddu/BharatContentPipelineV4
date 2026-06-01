using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record SeasonalRow(int T, double Observed, double Seasonal, double Residual);

public sealed record SeasonalDecompositionReport(
    int SampleCount,
    int Period,
    double OverallMean,
    double SeasonalVariance,
    double ResidualVariance,
    double SeasonalStrength,
    IReadOnlyList<double> SeasonalProfile,
    IReadOnlyList<SeasonalRow> Rows,
    string Reason);

public static class SeasonalDecomposer
{
    private const string Ns = "VL.cog.seasonal";

    public static SeasonalDecompositionReport Decompose(IEnumerable<double> values, int period)
    {
        if (values is null) throw new ArgumentNullException(nameof(values));
        if (period < 2)
            throw new ArgumentOutOfRangeException(nameof(period), "Period must be >= 2.");

        var arr = values.ToArray();
        foreach (var v in arr)
        {
            if (double.IsNaN(v) || double.IsInfinity(v))
                throw new ArgumentException("Values must be finite.", nameof(values));
        }
        int n = arr.Length;
        if (n < period * 2)
            throw new ArgumentException("At least 2*period samples are required.", nameof(values));

        double overall = arr.Sum() / n;

        var profile = new double[period];
        var counts = new int[period];
        for (int i = 0; i < n; i++)
        {
            int phase = i % period;
            profile[phase] += arr[i] - overall;
            counts[phase]++;
        }
        for (int p = 0; p < period; p++)
        {
            profile[p] = counts[p] > 0 ? profile[p] / counts[p] : 0;
        }
        // Centre the profile so it sums to zero.
        double profMean = profile.Sum() / period;
        for (int p = 0; p < period; p++)
        {
            profile[p] -= profMean;
        }

        var rows = new List<SeasonalRow>(n);
        double seasonalSse = 0, residualSse = 0;
        for (int i = 0; i < n; i++)
        {
            double s = profile[i % period];
            double r = arr[i] - overall - s;
            seasonalSse += s * s;
            residualSse += r * r;
            rows.Add(new SeasonalRow(i, arr[i], s, r));
        }
        double seasonalVar = seasonalSse / n;
        double residualVar = residualSse / n;
        double total = seasonalVar + residualVar;
        double strength = total > 1e-12 ? seasonalVar / total : 0;

        string reason = string.Format(
            CultureInfo.InvariantCulture,
            "{0} n={1} period={2} overall={3:F6} seasonalVar={4:F6} residualVar={5:F6} strength={6:F4}",
            Ns, n, period, overall, seasonalVar, residualVar, strength);

        return new SeasonalDecompositionReport(
            n, period, overall, seasonalVar, residualVar, strength, profile, rows, reason);
    }
}
