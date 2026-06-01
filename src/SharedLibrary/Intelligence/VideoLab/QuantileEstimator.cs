using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record QuantileRow(double P, double Value);

public sealed record QuantileEstimateReport(
    int SampleCount,
    double Min,
    double Max,
    double Median,
    IReadOnlyList<QuantileRow> Rows,
    string Reason);

public static class QuantileEstimator
{
    private const string Ns = "VL.cog.quantile";

    public static QuantileEstimateReport Estimate(IEnumerable<double> values, IEnumerable<double> probabilities)
    {
        if (values is null) throw new ArgumentNullException(nameof(values));
        if (probabilities is null) throw new ArgumentNullException(nameof(probabilities));

        var arr = values.ToArray();
        if (arr.Length == 0)
            throw new ArgumentException("At least 1 value is required.", nameof(values));
        foreach (var v in arr)
        {
            if (double.IsNaN(v) || double.IsInfinity(v))
                throw new ArgumentException("Values must be finite.", nameof(values));
        }
        var sorted = arr.OrderBy(v => v).ToArray();

        var probs = probabilities.ToArray();
        if (probs.Length == 0)
            throw new ArgumentException("At least 1 probability is required.", nameof(probabilities));
        foreach (var p in probs)
        {
            if (double.IsNaN(p) || p < 0 || p > 1)
                throw new ArgumentOutOfRangeException(nameof(probabilities), "Probabilities must be in [0,1].");
        }

        var rows = probs.Select(p => new QuantileRow(p, Quantile(sorted, p))).ToList();

        double min = sorted[0];
        double max = sorted[^1];
        double median = Quantile(sorted, 0.5);

        string reason = string.Format(
            CultureInfo.InvariantCulture,
            "{0} n={1} min={2:F6} median={3:F6} max={4:F6} probs={5}",
            Ns, sorted.Length, min, median, max, probs.Length);

        return new QuantileEstimateReport(sorted.Length, min, max, median, rows, reason);
    }

    private static double Quantile(double[] sorted, double p)
    {
        int n = sorted.Length;
        double pos = p * (n - 1);
        int lo = (int)Math.Floor(pos);
        int hi = (int)Math.Ceiling(pos);
        if (lo == hi) return sorted[lo];
        double frac = pos - lo;
        return sorted[lo] * (1 - frac) + sorted[hi] * frac;
    }
}
