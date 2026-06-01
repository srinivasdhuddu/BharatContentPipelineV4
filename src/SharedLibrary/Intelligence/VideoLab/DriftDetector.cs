// ============================================================================
// DriftDetector — Innovation 5.9am
// ============================================================================
// 61ST FUSION. The DISTRIBUTION-DRIFT axis. Given two histograms
// (baseline and current) over the same ordered set of buckets,
// compute the population stability index (PSI):
//   psi = Σ_i (p_i - q_i) * ln(p_i / q_i)
// where p,q are normalised proportions; zero proportions are floored
// at ε=1e-6 to keep ln finite. Conventional bands:
//   PSI < 0.1   → No drift
//   0.1..0.25   → Moderate drift
//   ≥ 0.25      → Significant drift
//
// Pure: no I/O, no clock, no DI.
//
// Discipline: §I-2 pure projection · §I-3 math visible · §K rule #5.
// ============================================================================

using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.VideoLab;

public enum DriftBand { None, Moderate, Significant }

public sealed record DriftReport(
    int BucketCount,
    long BaselineTotal,
    long CurrentTotal,
    double Psi,
    DriftBand Band,
    string Reason);

public static class DriftDetector
{
    private const string Ns = "VL.cog.drift";
    private const double Eps = 1e-6;

    public static DriftReport Detect(IReadOnlyList<long> baseline, IReadOnlyList<long> current)
    {
        ArgumentNullException.ThrowIfNull(baseline);
        ArgumentNullException.ThrowIfNull(current);
        if (baseline.Count != current.Count)
            throw new ArgumentException("Bucket counts differ.", nameof(current));

        long bSum = 0, cSum = 0;
        for (int i = 0; i < baseline.Count; i++)
        {
            if (baseline[i] < 0) throw new ArgumentOutOfRangeException(nameof(baseline));
            if (current[i] < 0) throw new ArgumentOutOfRangeException(nameof(current));
            bSum += baseline[i];
            cSum += current[i];
        }

        double psi = 0;
        if (bSum > 0 && cSum > 0)
        {
            for (int i = 0; i < baseline.Count; i++)
            {
                double p = (double)baseline[i] / bSum;
                double q = (double)current[i] / cSum;
                if (p < Eps) p = Eps;
                if (q < Eps) q = Eps;
                psi += (p - q) * Math.Log(p / q);
            }
        }

        DriftBand band =
            psi < 0.1 ? DriftBand.None :
            psi < 0.25 ? DriftBand.Moderate :
            DriftBand.Significant;

        return new DriftReport(
            BucketCount: baseline.Count,
            BaselineTotal: bSum,
            CurrentTotal: cSum,
            Psi: psi,
            Band: band,
            Reason: $"{Ns}: buckets={baseline.Count}, totals={bSum}/{cSum}; psi={psi:0.000}, band={band}.");
    }
}
