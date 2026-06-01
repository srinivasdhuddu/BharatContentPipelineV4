// ============================================================================
// SeasonalityDetector — Innovation 5.9ai
// ============================================================================
// 57TH FUSION. The SEASONALITY-DISCOVERY axis. Given a series of
// observations and a period P (e.g. 7 for weekday seasonality),
// average the observations into P phase buckets and compute the
// seasonality strength:
//   strength = stdev(phaseMeans) / mean(phaseMeans)
// (the coefficient of variation across phases). High strength ⇒ strong
// periodicity. Mean of zero yields strength = 0.
//
// Pure: no I/O, no clock, no DI.
//
// Discipline: §I-2 pure projection · §I-3 math visible · §K rule #5.
// ============================================================================

using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record SeasonalityReport(
    int Period,
    int ObservationCount,
    IReadOnlyList<double> PhaseMeans,
    double Strength,
    int PeakPhase,
    int TroughPhase,
    string Reason);

public static class SeasonalityDetector
{
    private const string Ns = "VL.cog.season";

    public static SeasonalityReport Detect(IReadOnlyList<double> observations, int period)
    {
        ArgumentNullException.ThrowIfNull(observations);
        if (period < 2) throw new ArgumentOutOfRangeException(nameof(period));

        if (observations.Count == 0)
        {
            return new SeasonalityReport(period, 0, Array.Empty<double>(), 0, -1, -1,
                $"{Ns}: empty series; period={period}.");
        }

        var sums = new double[period];
        var counts = new int[period];
        for (int i = 0; i < observations.Count; i++)
        {
            double v = observations[i];
            if (double.IsNaN(v)) throw new ArgumentException("NaN observation.", nameof(observations));
            int phase = i % period;
            sums[phase] += v;
            counts[phase]++;
        }

        var means = new double[period];
        double meanOfMeans = 0;
        int filled = 0;
        for (int p = 0; p < period; p++)
        {
            means[p] = counts[p] == 0 ? 0 : sums[p] / counts[p];
            if (counts[p] > 0) { meanOfMeans += means[p]; filled++; }
        }
        meanOfMeans = filled == 0 ? 0 : meanOfMeans / filled;

        double variance = 0;
        if (filled > 0)
        {
            for (int p = 0; p < period; p++)
            {
                if (counts[p] == 0) continue;
                double d = means[p] - meanOfMeans;
                variance += d * d;
            }
            variance /= filled;
        }
        double stdev = Math.Sqrt(variance);
        double strength = meanOfMeans == 0 ? 0 : stdev / Math.Abs(meanOfMeans);

        int peak = 0, trough = 0;
        for (int p = 1; p < period; p++)
        {
            if (means[p] > means[peak]) peak = p;
            if (means[p] < means[trough]) trough = p;
        }

        return new SeasonalityReport(
            Period: period,
            ObservationCount: observations.Count,
            PhaseMeans: means,
            Strength: strength,
            PeakPhase: peak,
            TroughPhase: trough,
            Reason: $"{Ns}: n={observations.Count}, period={period}; strength={strength:0.000}, peak={peak}, trough={trough}.");
    }
}
