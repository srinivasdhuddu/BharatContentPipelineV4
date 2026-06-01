using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record CheegerBound(
    double Lambda2,
    double LowerBound,
    double UpperBound,
    double Conductance,
    IReadOnlyList<bool> SweepCutSide,
    string Reason);

/// <summary>
/// Cheeger inequality bounds for graph conductance phi(G) (sparsest cut)
/// using the second-smallest eigenvalue lambda_2 of the symmetric
/// normalised Laplacian. The two-sided bound is
/// lambda_2 / 2 &lt;= phi(G) &lt;= sqrt(2 lambda_2). The upper bound is
/// achieved constructively by Fiedler sweep-cut; we return both the
/// algebraic bounds and the conductance of the actual best sweep-cut so a
/// caller can verify lambda_2/2 &lt;= phi_observed &lt;= sqrt(2 lambda_2).
/// </summary>
public static class CheegerInequalityBound
{
    private const string Ns = "VL.cog.cheeger";

    public static CheegerBound Compute(double[,] weights)
    {
        if (weights is null) throw new ArgumentNullException(nameof(weights));
        int n = weights.GetLength(0);
        if (weights.GetLength(1) != n) throw new ArgumentException("weights must be square.", nameof(weights));
        if (n < 2) throw new ArgumentException("at least 2 nodes required.", nameof(weights));
        for (int i = 0; i < n; i++)
            for (int j = 0; j < n; j++)
                if (weights[i, j] < 0) throw new ArgumentOutOfRangeException(nameof(weights), "weights must be non-negative.");

        // Build symmetric normalised Laplacian L_sym.
        var deg = new double[n];
        double totalVol = 0;
        for (int i = 0; i < n; i++)
        {
            double s = 0;
            for (int j = 0; j < n; j++) if (i != j) s += weights[i, j];
            deg[i] = s; totalVol += s;
        }
        var Lsym = new double[n, n];
        for (int i = 0; i < n; i++)
        {
            double di = deg[i] > 0 ? 1.0 / Math.Sqrt(deg[i]) : 0.0;
            for (int j = 0; j < n; j++)
            {
                double dj = deg[j] > 0 ? 1.0 / Math.Sqrt(deg[j]) : 0.0;
                Lsym[i, j] = (i == j ? (deg[i] > 0 ? 1.0 : 1.0) : 0.0) - di * dj * weights[i, j];
            }
        }

        // Approximate lambda_2 via shifted power iteration on (alpha I - L_sym), deflated against D^{1/2} 1.
        // For connected graph, smallest L_sym eigenvalue is 0 with eigenvector D^{1/2} 1.
        var d12 = new double[n];
        for (int i = 0; i < n; i++) d12[i] = Math.Sqrt(deg[i]);
        double d12norm2 = 0; for (int i = 0; i < n; i++) d12norm2 += d12[i] * d12[i];

        double alpha = 0;
        for (int i = 0; i < n; i++) alpha += Lsym[i, i];
        alpha *= 2;

        var v = new double[n];
        for (int i = 0; i < n; i++) v[i] = i - (n - 1) / 2.0;
        DeflateD12(v, d12, d12norm2, n);
        Normalise(v, n);

        for (int it = 0; it < 500; it++)
        {
            var w = new double[n];
            for (int i = 0; i < n; i++)
            {
                double s = alpha * v[i];
                for (int j = 0; j < n; j++) s -= Lsym[i, j] * v[j];
                w[i] = s;
            }
            DeflateD12(w, d12, d12norm2, n);
            double nrm = Normalise(w, n);
            if (nrm < 1e-300) break;
            double diff = 0;
            for (int i = 0; i < n; i++) diff += Math.Abs(w[i] - v[i]);
            v = w;
            if (diff < 1e-10) break;
        }

        // Rayleigh: lambda_2 = v^T L_sym v.
        double num = 0, den = 0;
        for (int i = 0; i < n; i++)
        {
            double s = 0;
            for (int j = 0; j < n; j++) s += Lsym[i, j] * v[j];
            num += v[i] * s; den += v[i] * v[i];
        }
        double lambda2 = den > 0 ? num / den : 0;
        if (lambda2 < 0) lambda2 = 0;

        // Sweep cut on D^{-1/2} v gives the Cheeger upper bound construction.
        var f = new double[n];
        for (int i = 0; i < n; i++) f[i] = deg[i] > 0 ? v[i] / Math.Sqrt(deg[i]) : v[i];

        var idx = new int[n];
        for (int i = 0; i < n; i++) idx[i] = i;
        Array.Sort(idx, (a, b) => f[a].CompareTo(f[b]));

        double bestPhi = double.PositiveInfinity;
        int bestK = 1;
        var inA = new bool[n];
        for (int k = 1; k < n; k++)
        {
            inA[idx[k - 1]] = true;
            double cut = 0, volA = 0;
            for (int i = 0; i < n; i++)
            {
                if (inA[i]) volA += deg[i];
                for (int j = i + 1; j < n; j++)
                    if (inA[i] != inA[j]) cut += weights[i, j];
            }
            double volB = totalVol - volA;
            double minVol = Math.Min(volA, volB);
            if (minVol <= 0) continue;
            double phi = cut / minVol;
            if (phi < bestPhi) { bestPhi = phi; bestK = k; }
        }

        var side = new bool[n];
        for (int k = 0; k < bestK; k++) side[idx[k]] = true;

        double lo = lambda2 / 2.0;
        double hi = Math.Sqrt(2.0 * lambda2);

        return new CheegerBound(lambda2, lo, hi, bestPhi, side,
            $"{Ns} n={n}, lambda2={lambda2:G6}, lo={lo:G6}, hi={hi:G6}, phi={bestPhi:G6}");
    }

    private static void DeflateD12(double[] v, double[] d12, double d12norm2, int n)
    {
        double dot = 0;
        for (int i = 0; i < n; i++) dot += v[i] * d12[i];
        double c = dot / d12norm2;
        for (int i = 0; i < n; i++) v[i] -= c * d12[i];
    }

    private static double Normalise(double[] v, int n)
    {
        double s = 0;
        for (int i = 0; i < n; i++) s += v[i] * v[i];
        s = Math.Sqrt(s);
        if (s > 0) for (int i = 0; i < n; i++) v[i] /= s;
        return s;
    }
}
