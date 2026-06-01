using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record ConfidenceIntervalReport(
    int SampleCount,
    double Mean,
    double StdDev,
    double StdError,
    double Confidence,
    double TCritical,
    double Lower,
    double Upper,
    double HalfWidth,
    string Reason);

public static class ConfidenceIntervalProjector
{
    private const string Ns = "VL.cog.ci";

    public static ConfidenceIntervalReport Project(IEnumerable<double> values, double confidence = 0.95)
    {
        if (values is null) throw new ArgumentNullException(nameof(values));
        if (double.IsNaN(confidence) || confidence <= 0 || confidence >= 1)
            throw new ArgumentOutOfRangeException(nameof(confidence), "Confidence must be in (0,1).");

        var arr = values.ToArray();
        if (arr.Length < 2)
            throw new ArgumentException("At least 2 values are required.", nameof(values));
        foreach (var v in arr)
        {
            if (double.IsNaN(v) || double.IsInfinity(v))
                throw new ArgumentException("Values must be finite.", nameof(values));
        }

        int n = arr.Length;
        double mean = arr.Sum() / n;
        double sse = arr.Sum(v => (v - mean) * (v - mean));
        double sampleStd = Math.Sqrt(sse / (n - 1));
        double stdErr = sampleStd / Math.Sqrt(n);

        double tcrit = TCritical(confidence, n - 1);
        double half = tcrit * stdErr;
        double lower = mean - half;
        double upper = mean + half;

        string reason = string.Format(
            CultureInfo.InvariantCulture,
            "{0} n={1} mean={2:F6} std={3:F6} se={4:F6} c={5:F4} t={6:F4} half={7:F6}",
            Ns, n, mean, sampleStd, stdErr, confidence, tcrit, half);

        return new ConfidenceIntervalReport(n, mean, sampleStd, stdErr, confidence, tcrit, lower, upper, half, reason);
    }

    // Two-sided t critical value via inverse-incomplete-beta surrogate using
    // the Cornish-Fisher-style approximation good enough for df>=2 and common
    // confidence levels. The lab is pure / no SciPy dependency.
    private static double TCritical(double confidence, int df)
    {
        // Two-sided alpha
        double alpha = 1.0 - confidence;
        double p = 1.0 - alpha / 2.0;          // upper-tail target
        double z = NormalQuantile(p);
        // Hill's approximation for t-distribution quantile
        double g1 = (z * z * z + z) / 4.0;
        double g2 = (5 * z * z * z * z * z + 16 * z * z * z + 3 * z) / 96.0;
        double g3 = (3 * z * z * z * z * z * z * z + 19 * z * z * z * z * z + 17 * z * z * z - 15 * z) / 384.0;
        double g4 = (79 * Math.Pow(z, 9) + 776 * Math.Pow(z, 7) + 1482 * Math.Pow(z, 5)
                     - 1920 * z * z * z - 945 * z) / 92160.0;
        double t = z + g1 / df + g2 / (df * df) + g3 / (df * df * df) + g4 / (df * df * df * df);
        return t;
    }

    // Beasley-Springer-Moro inverse normal CDF.
    private static double NormalQuantile(double p)
    {
        double[] a = { -3.969683028665376e+01, 2.209460984245205e+02, -2.759285104469687e+02,
                        1.383577518672690e+02, -3.066479806614716e+01, 2.506628277459239e+00 };
        double[] b = { -5.447609879822406e+01, 1.615858368580409e+02, -1.556989798598866e+02,
                        6.680131188771972e+01, -1.328068155288572e+01 };
        double[] c = { -7.784894002430293e-03, -3.223964580411365e-01, -2.400758277161838e+00,
                       -2.549732539343734e+00, 4.374664141464968e+00, 2.938163982698783e+00 };
        double[] d = { 7.784695709041462e-03, 3.224671290700398e-01, 2.445134137142996e+00,
                        3.754408661907416e+00 };
        double pLow = 0.02425;
        double pHigh = 1 - pLow;
        double q, r, x;
        if (p < pLow)
        {
            q = Math.Sqrt(-2 * Math.Log(p));
            x = (((((c[0] * q + c[1]) * q + c[2]) * q + c[3]) * q + c[4]) * q + c[5])
                / ((((d[0] * q + d[1]) * q + d[2]) * q + d[3]) * q + 1);
        }
        else if (p <= pHigh)
        {
            q = p - 0.5;
            r = q * q;
            x = (((((a[0] * r + a[1]) * r + a[2]) * r + a[3]) * r + a[4]) * r + a[5]) * q
                / (((((b[0] * r + b[1]) * r + b[2]) * r + b[3]) * r + b[4]) * r + 1);
        }
        else
        {
            q = Math.Sqrt(-2 * Math.Log(1 - p));
            x = -(((((c[0] * q + c[1]) * q + c[2]) * q + c[3]) * q + c[4]) * q + c[5])
                / ((((d[0] * q + d[1]) * q + d[2]) * q + d[3]) * q + 1);
        }
        return x;
    }
}
