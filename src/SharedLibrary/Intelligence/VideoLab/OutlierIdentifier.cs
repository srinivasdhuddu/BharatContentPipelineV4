// ============================================================================
// OutlierIdentifier — Innovation 5.9bb
// ============================================================================
// 76TH FUSION. The OUTLIER axis. Given a sample of (name, value) probes,
// flag outliers using two complementary tests:
//   - Z-score: |value - mean| / stdev > zThreshold (default 3).
//   - IQR fence: value < Q1 - k*IQR  OR  value > Q3 + k*IQR (k=1.5 default).
// A probe is "outlier" if either test flags it. Severity = max(zScore,
// iqrDistance/IQR) for ranking. Quartiles by linear interpolation on a
// sorted sample.
//
// Pure: no I/O, no clock, no DI.
//
// Discipline: §I-2 pure projection · §I-3 math visible · §K rule #5.
// ============================================================================

using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record OutlierProbe(string Name, double Value)
{
    public string Name { get; } = string.IsNullOrWhiteSpace(Name)
        ? throw new ArgumentException("Name required.", nameof(Name))
        : Name;
}

public sealed record OutlierRow(string Name, double Value, double ZScore, bool ZFlag, bool IqrFlag, bool IsOutlier, double Severity);

public sealed record OutlierReport(
    int ProbeCount,
    double Mean,
    double StdDev,
    double Q1,
    double Median,
    double Q3,
    int OutlierCount,
    IReadOnlyList<OutlierRow> Outliers,
    IReadOnlyList<OutlierRow> Rows,
    string Reason);

public static class OutlierIdentifier
{
    private const string Ns = "VL.cog.outlier";

    public static OutlierReport Identify(IEnumerable<OutlierProbe> probes, double zThreshold = 3.0, double iqrK = 1.5)
    {
        ArgumentNullException.ThrowIfNull(probes);
        if (!(zThreshold > 0))
            throw new ArgumentOutOfRangeException(nameof(zThreshold), "zThreshold must be > 0.");
        if (!(iqrK >= 0))
            throw new ArgumentOutOfRangeException(nameof(iqrK), "iqrK must be >= 0.");

        var arr = probes.ToArray();
        int n = arr.Length;
        if (n == 0)
        {
            return new OutlierReport(0, 0, 0, 0, 0, 0, 0,
                Array.Empty<OutlierRow>(), Array.Empty<OutlierRow>(),
                $"{Ns}: empty probe set.");
        }

        double mean = arr.Average(p => p.Value);
        double variance = arr.Sum(p => (p.Value - mean) * (p.Value - mean)) / n;
        double std = Math.Sqrt(variance);

        var sorted = arr.Select(p => p.Value).OrderBy(v => v).ToArray();
        double Pct(double q)
        {
            double pos = q * (sorted.Length - 1);
            int lo = (int)Math.Floor(pos);
            int hi = (int)Math.Ceiling(pos);
            if (lo == hi) return sorted[lo];
            double frac = pos - lo;
            return sorted[lo] + frac * (sorted[hi] - sorted[lo]);
        }
        double q1 = Pct(0.25), median = Pct(0.5), q3 = Pct(0.75);
        double iqr = q3 - q1;
        double lowFence = q1 - iqrK * iqr;
        double highFence = q3 + iqrK * iqr;

        var rows = new List<OutlierRow>(n);
        foreach (var p in arr)
        {
            double z = std > 0 ? (p.Value - mean) / std : 0;
            bool zFlag = Math.Abs(z) > zThreshold;
            bool iqrFlag = iqr > 0 && (p.Value < lowFence || p.Value > highFence);
            double iqrDist = iqrFlag
                ? Math.Max(lowFence - p.Value, p.Value - highFence) / Math.Max(iqr, 1e-12)
                : 0;
            double severity = Math.Max(Math.Abs(z), iqrDist);
            rows.Add(new OutlierRow(p.Name, p.Value, z, zFlag, iqrFlag, zFlag || iqrFlag, severity));
        }

        var outliers = rows
            .Where(r => r.IsOutlier)
            .OrderByDescending(r => r.Severity)
            .ThenBy(r => r.Name, StringComparer.Ordinal)
            .ToList();

        string reason = $"{Ns}: scanned {n} probe(s); mean={mean:F3}, std={std:F3}, IQR={iqr:F3}; outliers={outliers.Count}.";
        return new OutlierReport(n, mean, std, q1, median, q3, outliers.Count, outliers, rows, reason);
    }
}
