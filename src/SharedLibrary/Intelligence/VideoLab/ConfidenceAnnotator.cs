// ============================================================================
// ConfidenceAnnotator — Innovation 5.9l
// ============================================================================
// THIRTY-FOURTH FUSION. The CONFIDENCE axis. Pure projection over a
// numeric series: returns Mean, sample StdDev (Bessel-corrected, n-1
// denominator), and a Wald-style 95% confidence interval around the mean
// using z=1.96. When n<2 the CI is degenerate (Lower=Upper=Mean) and
// IsCiValid=false. Operator UI overlays this on every score the lab emits.
//
// Pure: no clock, no I/O. Deterministic. Math fully visible.
//
//   mean   = Σ x_i / n
//   var    = Σ (x_i - mean)² / (n-1)
//   stddev = √var
//   sem    = stddev / √n
//   ci95   = mean ± 1.96·sem
// ============================================================================

using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record ConfidenceReport(
    double Mean,
    double StdDev,
    double Lower95,
    double Upper95,
    int SampleCount,
    bool IsCiValid,
    string Reason);

public static class ConfidenceAnnotator
{
    private const string Ns  = "VL.cog.confidence";
    private const double Z95 = 1.96;

    public static ConfidenceReport Annotate(IReadOnlyList<double> samples)
    {
        if (samples is null) throw new ArgumentNullException(nameof(samples));

        int n = samples.Count;
        if (n == 0)
        {
            return new ConfidenceReport(
                Mean: 0, StdDev: 0, Lower95: 0, Upper95: 0,
                SampleCount: 0, IsCiValid: false,
                Reason: $"{Ns} empty");
        }

        double sum = 0;
        for (int i = 0; i < n; i++) sum += samples[i];
        double mean = sum / n;

        if (n < 2)
        {
            return new ConfidenceReport(
                Mean: mean, StdDev: 0, Lower95: mean, Upper95: mean,
                SampleCount: n, IsCiValid: false,
                Reason: $"{Ns} n={n} singleton");
        }

        double sqSum = 0;
        for (int i = 0; i < n; i++)
        {
            double d = samples[i] - mean;
            sqSum += d * d;
        }
        double variance = sqSum / (n - 1);
        double stddev   = Math.Sqrt(variance);
        double sem      = stddev / Math.Sqrt(n);
        double lower    = mean - Z95 * sem;
        double upper    = mean + Z95 * sem;

        return new ConfidenceReport(
            Mean: mean, StdDev: stddev, Lower95: lower, Upper95: upper,
            SampleCount: n, IsCiValid: true,
            Reason: $"{Ns} n={n} mean={mean:F4} stddev={stddev:F4}");
    }
}
