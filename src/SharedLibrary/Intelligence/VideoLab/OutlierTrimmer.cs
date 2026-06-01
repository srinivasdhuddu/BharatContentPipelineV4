using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record TrimmedRow(string Id, double Value, bool Kept);

public sealed record OutlierTrimReport(
    int SampleCount,
    int KeptCount,
    int TrimmedCount,
    double Q1,
    double Q3,
    double Iqr,
    double LowerFence,
    double UpperFence,
    double RetainedFraction,
    IReadOnlyList<TrimmedRow> Rows,
    string Reason);

public static class OutlierTrimmer
{
    private const string Ns = "VL.cog.outliertrim";

    public static OutlierTrimReport Trim(IEnumerable<AnomalySample> samples, double k = 1.5)
    {
        if (samples is null) throw new ArgumentNullException(nameof(samples));
        if (double.IsNaN(k) || double.IsInfinity(k) || k <= 0)
            throw new ArgumentOutOfRangeException(nameof(k), "Fence factor k must be finite and positive.");

        var list = samples.ToList();
        if (list.Count < 4)
            throw new ArgumentException("At least 4 samples are required for IQR.", nameof(samples));

        int n = list.Count;
        var sorted = list.Select(s => s.Value).OrderBy(v => v).ToArray();
        double q1 = Quantile(sorted, 0.25);
        double q3 = Quantile(sorted, 0.75);
        double iqr = q3 - q1;
        double lower = q1 - k * iqr;
        double upper = q3 + k * iqr;

        var rows = new List<TrimmedRow>(n);
        int kept = 0;
        foreach (var s in list)
        {
            bool keepIt = s.Value >= lower && s.Value <= upper;
            if (keepIt) kept++;
            rows.Add(new TrimmedRow(s.Id, s.Value, keepIt));
        }
        int trimmed = n - kept;
        double retained = (double)kept / n;

        string reason = string.Format(
            CultureInfo.InvariantCulture,
            "{0} n={1} q1={2:F6} q3={3:F6} iqr={4:F6} k={5:F3} fence=[{6:F4},{7:F4}] kept={8} trimmed={9}",
            Ns, n, q1, q3, iqr, k, lower, upper, kept, trimmed);

        return new OutlierTrimReport(n, kept, trimmed, q1, q3, iqr, lower, upper, retained, rows, reason);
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
