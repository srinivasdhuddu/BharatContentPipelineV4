using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record KolmogorovSmirnovReport(
    double Statistic,
    double PValueAsymptotic,
    int N1,
    int N2,
    string Reason);

/// <summary>
/// Two-sample Kolmogorov-Smirnov test: D = sup_x |F1(x) - F2(x)|.
/// Asymptotic p-value:
///   n_e = n1 n2 / (n1 + n2)
///   lambda = (sqrt(n_e) + 0.12 + 0.11 / sqrt(n_e)) * D
///   Q(lambda) = 2 * sum_{k=1}^{inf} (-1)^{k-1} exp(-2 k^2 lambda^2)
/// (Stephens 1970 finite-sample correction; converges rapidly).
/// </summary>
public static class KolmogorovSmirnov
{
    private const string Ns = "VL.cog.ks";

    public static KolmogorovSmirnovReport Run(IReadOnlyList<double> sample1, IReadOnlyList<double> sample2)
    {
        if (sample1 is null) throw new ArgumentNullException(nameof(sample1));
        if (sample2 is null) throw new ArgumentNullException(nameof(sample2));
        int n1 = sample1.Count, n2 = sample2.Count;
        if (n1 < 1) throw new ArgumentException("sample1 needs >= 1 observation", nameof(sample1));
        if (n2 < 1) throw new ArgumentException("sample2 needs >= 1 observation", nameof(sample2));

        var a = new double[n1]; for (int i = 0; i < n1; i++) a[i] = sample1[i]; Array.Sort(a);
        var b = new double[n2]; for (int i = 0; i < n2; i++) b[i] = sample2[i]; Array.Sort(b);

        int i1 = 0, i2 = 0;
        double f1 = 0, f2 = 0, D = 0;
        while (i1 < n1 && i2 < n2)
        {
            double d1 = a[i1], d2 = b[i2];
            if (d1 <= d2) { i1++; f1 = (double)i1 / n1; }
            if (d2 <= d1) { i2++; f2 = (double)i2 / n2; }
            double diff = Math.Abs(f1 - f2);
            if (diff > D) D = diff;
        }
        // Tail; remaining points only push one CDF.
        while (i1 < n1) { i1++; f1 = (double)i1 / n1; double diff = Math.Abs(f1 - f2); if (diff > D) D = diff; }
        while (i2 < n2) { i2++; f2 = (double)i2 / n2; double diff = Math.Abs(f1 - f2); if (diff > D) D = diff; }

        double ne = (double)n1 * n2 / (n1 + n2);
        double lambda = (Math.Sqrt(ne) + 0.12 + 0.11 / Math.Sqrt(ne)) * D;
        double p = KolmogorovQ(lambda);

        return new KolmogorovSmirnovReport(D, p, n1, n2,
            $"{Ns}: n1={n1}, n2={n2}, D={D}, p={p}; asymptotic Stephens correction.");
    }

    private static double KolmogorovQ(double lambda)
    {
        if (lambda <= 0) return 1.0;
        const double EPS1 = 1e-3;
        const double EPS2 = 1e-12;
        double a2 = -2.0 * lambda * lambda;
        double sum = 0, fac = 2.0, prev = 0;
        for (int k = 1; k <= 200; k++)
        {
            double term = fac * Math.Exp(a2 * k * k);
            sum += term;
            if (Math.Abs(term) <= EPS1 * prev || Math.Abs(term) <= EPS2 * sum) return Math.Max(0, Math.Min(1, sum));
            fac = -fac;
            prev = Math.Abs(term);
        }
        return Math.Max(0, Math.Min(1, sum));
    }
}
