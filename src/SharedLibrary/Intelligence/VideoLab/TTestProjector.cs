using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record TTestReport(
    double TStatistic,
    double DegreesOfFreedom,
    double PValueTwoSided,
    double Mean1,
    double Mean2,
    double Variance1,
    double Variance2,
    int N1,
    int N2,
    string Reason);

/// <summary>
/// Welch's two-sample t-test (unequal variances).
///   t = (mean1 - mean2) / sqrt(s1^2/n1 + s2^2/n2)
///   df = (s1^2/n1 + s2^2/n2)^2 / ((s1^2/n1)^2/(n1-1) + (s2^2/n2)^2/(n2-1))   (Welch-Satterthwaite)
/// Two-sided p-value computed from the regularised incomplete beta function:
///   p = I_{df/(df+t^2)}(df/2, 1/2).
/// </summary>
public static class TTestProjector
{
    private const string Ns = "VL.cog.ttest";

    public static TTestReport Run(IReadOnlyList<double> sample1, IReadOnlyList<double> sample2)
    {
        if (sample1 is null) throw new ArgumentNullException(nameof(sample1));
        if (sample2 is null) throw new ArgumentNullException(nameof(sample2));
        int n1 = sample1.Count, n2 = sample2.Count;
        if (n1 < 2) throw new ArgumentException("sample1 needs >= 2 observations", nameof(sample1));
        if (n2 < 2) throw new ArgumentException("sample2 needs >= 2 observations", nameof(sample2));

        double m1 = 0, m2 = 0;
        for (int i = 0; i < n1; i++) m1 += sample1[i]; m1 /= n1;
        for (int i = 0; i < n2; i++) m2 += sample2[i]; m2 /= n2;
        double v1 = 0, v2 = 0;
        for (int i = 0; i < n1; i++) { double d = sample1[i] - m1; v1 += d * d; } v1 /= (n1 - 1);
        for (int i = 0; i < n2; i++) { double d = sample2[i] - m2; v2 += d * d; } v2 /= (n2 - 1);

        double se2 = v1 / n1 + v2 / n2;
        if (se2 <= 0) throw new InvalidOperationException($"{Ns}: zero pooled standard error.");
        double t = (m1 - m2) / Math.Sqrt(se2);
        double a = v1 / n1, b = v2 / n2;
        double df = (a + b) * (a + b) / (a * a / (n1 - 1) + b * b / (n2 - 1));
        double x = df / (df + t * t);
        double p = RegBetaI(df / 2.0, 0.5, x);

        return new TTestReport(t, df, p, m1, m2, v1, v2, n1, n2,
            $"{Ns}: n1={n1}, n2={n2}, t={t}, df={df}, p={p}; Welch-Satterthwaite.");
    }

    // Regularised incomplete beta I_x(a,b) via Lentz's continued fraction (Numerical Recipes).
    private static double RegBetaI(double a, double b, double x)
    {
        if (x <= 0) return 0;
        if (x >= 1) return 1;
        double bt = Math.Exp(LogGamma(a + b) - LogGamma(a) - LogGamma(b) + a * Math.Log(x) + b * Math.Log(1 - x));
        if (x < (a + 1) / (a + b + 2))
            return bt * BetaCf(a, b, x) / a;
        return 1.0 - bt * BetaCf(b, a, 1 - x) / b;
    }

    private static double BetaCf(double a, double b, double x)
    {
        const int MAX = 200;
        const double EPS = 3e-16;
        const double FPMIN = 1e-300;
        double qab = a + b, qap = a + 1, qam = a - 1;
        double c = 1.0;
        double d = 1.0 - qab * x / qap;
        if (Math.Abs(d) < FPMIN) d = FPMIN;
        d = 1.0 / d;
        double h = d;
        for (int m = 1; m <= MAX; m++)
        {
            int m2 = 2 * m;
            double aa = m * (b - m) * x / ((qam + m2) * (a + m2));
            d = 1.0 + aa * d; if (Math.Abs(d) < FPMIN) d = FPMIN;
            c = 1.0 + aa / c; if (Math.Abs(c) < FPMIN) c = FPMIN;
            d = 1.0 / d; h *= d * c;
            aa = -(a + m) * (qab + m) * x / ((a + m2) * (qap + m2));
            d = 1.0 + aa * d; if (Math.Abs(d) < FPMIN) d = FPMIN;
            c = 1.0 + aa / c; if (Math.Abs(c) < FPMIN) c = FPMIN;
            d = 1.0 / d; double del = d * c; h *= del;
            if (Math.Abs(del - 1.0) < EPS) return h;
        }
        return h;
    }

    private static double LogGamma(double z)
    {
        // Lanczos approximation (g=7, n=9).
        double[] g = { 0.99999999999980993, 676.5203681218851, -1259.1392167224028,
                       771.32342877765313, -176.61502916214059, 12.507343278686905,
                       -0.13857109526572012, 9.9843695780195716e-6, 1.5056327351493116e-7 };
        if (z < 0.5) return Math.Log(Math.PI / Math.Sin(Math.PI * z)) - LogGamma(1 - z);
        z -= 1;
        double a = g[0];
        double t = z + 7.5;
        for (int i = 1; i < 9; i++) a += g[i] / (z + i);
        return 0.5 * Math.Log(2 * Math.PI) + (z + 0.5) * Math.Log(t) - t + Math.Log(a);
    }
}
