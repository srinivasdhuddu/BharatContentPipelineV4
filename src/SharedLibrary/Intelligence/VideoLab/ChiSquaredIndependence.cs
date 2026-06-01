using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record ChiSquaredReport(
    double Statistic,
    int DegreesOfFreedom,
    double PValue,
    int Rows,
    int Cols,
    string Reason);

/// <summary>
/// Pearson chi-squared test of independence on an r x c contingency table.
///   chi2 = sum_{i,j} (O_ij - E_ij)^2 / E_ij,   E_ij = (row_i * col_j) / N
///   df = (r - 1)(c - 1).
/// p-value = upper-tail of chi^2(df) at chi2 = 1 - P(df/2, chi2/2),
/// where P(a,x) is the regularised lower incomplete gamma function.
/// </summary>
public static class ChiSquaredIndependence
{
    private const string Ns = "VL.cog.chi2";

    public static ChiSquaredReport Run(IReadOnlyList<int[]> table)
    {
        if (table is null) throw new ArgumentNullException(nameof(table));
        int r = table.Count;
        if (r < 2) throw new ArgumentException("need >= 2 rows", nameof(table));
        int c = table[0].Length;
        if (c < 2) throw new ArgumentException("need >= 2 columns", nameof(table));
        for (int i = 0; i < r; i++)
            if (table[i] is null || table[i].Length != c)
                throw new ArgumentException($"row {i} length != {c}", nameof(table));

        var rowSum = new double[r];
        var colSum = new double[c];
        double N = 0;
        for (int i = 0; i < r; i++)
            for (int j = 0; j < c; j++)
            {
                if (table[i][j] < 0) throw new ArgumentOutOfRangeException(nameof(table), "negative count");
                rowSum[i] += table[i][j];
                colSum[j] += table[i][j];
                N += table[i][j];
            }
        if (N <= 0) throw new ArgumentException("table is all zero", nameof(table));

        double chi2 = 0;
        for (int i = 0; i < r; i++)
            for (int j = 0; j < c; j++)
            {
                double e = rowSum[i] * colSum[j] / N;
                if (e <= 0) continue;
                double diff = table[i][j] - e;
                chi2 += diff * diff / e;
            }
        int df = (r - 1) * (c - 1);
        double p = 1.0 - RegLowerGamma(df / 2.0, chi2 / 2.0);

        return new ChiSquaredReport(chi2, df, p, r, c,
            $"{Ns}: r={r}, c={c}, df={df}, chi2={chi2}, p={p}.");
    }

    // Regularised lower incomplete gamma P(a,x) = gamma(a,x) / Gamma(a) via series + CF (Numerical Recipes).
    private static double RegLowerGamma(double a, double x)
    {
        if (x <= 0) return 0;
        if (x < a + 1) return GammaSer(a, x);
        return 1.0 - GammaCf(a, x);
    }

    private static double GammaSer(double a, double x)
    {
        const int MAX = 200;
        const double EPS = 3e-16;
        double gln = LogGamma(a);
        double ap = a;
        double sum = 1.0 / a;
        double del = sum;
        for (int n = 1; n <= MAX; n++)
        {
            ap += 1.0;
            del *= x / ap;
            sum += del;
            if (Math.Abs(del) < Math.Abs(sum) * EPS) break;
        }
        return sum * Math.Exp(-x + a * Math.Log(x) - gln);
    }

    private static double GammaCf(double a, double x)
    {
        const int MAX = 200;
        const double EPS = 3e-16;
        const double FPMIN = 1e-300;
        double gln = LogGamma(a);
        double b = x + 1.0 - a;
        double c = 1.0 / FPMIN;
        double d = 1.0 / b;
        double h = d;
        for (int i = 1; i <= MAX; i++)
        {
            double an = -i * (i - a);
            b += 2.0;
            d = an * d + b; if (Math.Abs(d) < FPMIN) d = FPMIN;
            c = b + an / c; if (Math.Abs(c) < FPMIN) c = FPMIN;
            d = 1.0 / d;
            double del = d * c;
            h *= del;
            if (Math.Abs(del - 1.0) < EPS) break;
        }
        return Math.Exp(-x + a * Math.Log(x) - gln) * h;
    }

    private static double LogGamma(double z)
    {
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
