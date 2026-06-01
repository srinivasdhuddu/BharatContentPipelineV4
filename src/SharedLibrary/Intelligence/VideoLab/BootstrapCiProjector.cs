using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record BootstrapCiReport(
    double PointEstimate,
    double LowerBound,
    double UpperBound,
    double Confidence,
    int Resamples,
    int N,
    string Reason);

/// <summary>
/// Non-parametric bootstrap percentile confidence interval for the sample mean (Efron 1979).
/// Draws B resamples (with replacement) of size n via a deterministic seeded PRNG,
/// computes mean of each, and reports [q_alpha/2, q_{1 - alpha/2}] of those means.
/// </summary>
public static class BootstrapCiProjector
{
    private const string Ns = "VL.cog.boot";

    public static BootstrapCiReport Run(
        IReadOnlyList<double> sample,
        int resamples,
        double confidence,
        int seed)
    {
        if (sample is null) throw new ArgumentNullException(nameof(sample));
        int n = sample.Count;
        if (n < 2) throw new ArgumentException("sample needs >= 2 observations", nameof(sample));
        if (resamples <= 0) throw new ArgumentOutOfRangeException(nameof(resamples));
        if (confidence <= 0 || confidence >= 1) throw new ArgumentOutOfRangeException(nameof(confidence));

        // Point estimate.
        double mean = 0;
        for (int i = 0; i < n; i++) mean += sample[i];
        mean /= n;

        var rng = new Random(seed);
        var means = new double[resamples];
        for (int b = 0; b < resamples; b++)
        {
            double s = 0;
            for (int i = 0; i < n; i++) s += sample[rng.Next(n)];
            means[b] = s / n;
        }
        Array.Sort(means);

        double alpha = 1.0 - confidence;
        double loIdx = alpha / 2.0 * (resamples - 1);
        double hiIdx = (1.0 - alpha / 2.0) * (resamples - 1);
        double lo = Interp(means, loIdx);
        double hi = Interp(means, hiIdx);

        return new BootstrapCiReport(mean, lo, hi, confidence, resamples, n,
            $"{Ns}: n={n}, B={resamples}, confidence={confidence}, seed={seed}; percentile interval.");
    }

    private static double Interp(double[] sorted, double idx)
    {
        if (idx <= 0) return sorted[0];
        if (idx >= sorted.Length - 1) return sorted[sorted.Length - 1];
        int lo = (int)Math.Floor(idx);
        double frac = idx - lo;
        return sorted[lo] * (1 - frac) + sorted[lo + 1] * frac;
    }
}
