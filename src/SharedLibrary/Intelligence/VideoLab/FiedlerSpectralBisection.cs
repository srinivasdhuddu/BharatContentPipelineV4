using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record FiedlerResult(
    IReadOnlyList<bool> Side,
    IReadOnlyList<double> FiedlerVector,
    double FiedlerValue,
    string Reason);

/// <summary>
/// Spectral graph bisection via the Fiedler vector — the eigenvector
/// associated with the second-smallest eigenvalue of the combinatorial
/// Laplacian L = D - W (the "algebraic connectivity"). Computed by inverse
/// power iteration on (L + sigma I) deflated against the constant vector 1
/// (which spans the null space). Vertices are split by the sign of the
/// Fiedler entry, giving a balanced low-conductance bisection.
/// </summary>
public static class FiedlerSpectralBisection
{
    private const string Ns = "VL.cog.fiedler";
    private const int PowerIters = 500;
    private const double PowerTol = 1e-10;

    public static FiedlerResult Solve(double[,] weights)
    {
        if (weights is null) throw new ArgumentNullException(nameof(weights));
        int n = weights.GetLength(0);
        if (weights.GetLength(1) != n) throw new ArgumentException("weights must be square.", nameof(weights));
        if (n < 2) throw new ArgumentException("at least 2 nodes required.", nameof(weights));
        for (int i = 0; i < n; i++)
            for (int j = 0; j < n; j++)
                if (weights[i, j] < 0) throw new ArgumentOutOfRangeException(nameof(weights), "weights must be non-negative.");

        // Build L = D - W.
        var L = new double[n, n];
        for (int i = 0; i < n; i++)
        {
            double s = 0;
            for (int j = 0; j < n; j++) if (i != j) s += weights[i, j];
            L[i, i] = s;
            for (int j = 0; j < n; j++) if (i != j) L[i, j] = -weights[i, j];
        }

        // Power iteration on (alpha I - L) finds top eigenvector of -L = eigvec of smallest L eigval.
        // Deflate against constant vector (null space of L for connected graph) by subtracting mean each step.
        // Then top eigvec of (alpha I - L) restricted to 1-perp = Fiedler.
        double alpha = 0;
        for (int i = 0; i < n; i++) alpha += L[i, i];
        alpha *= 2; // upper bound on eigenvalues (Gershgorin-style)

        var v = new double[n];
        // Initial: orthogonal to 1 (deterministic).
        for (int i = 0; i < n; i++) v[i] = i - (n - 1) / 2.0;
        Deflate(v, n);
        Normalise(v, n);

        for (int it = 0; it < PowerIters; it++)
        {
            // w = (alpha I - L) v
            var w = new double[n];
            for (int i = 0; i < n; i++)
            {
                double s = alpha * v[i];
                for (int j = 0; j < n; j++) s -= L[i, j] * v[j];
                w[i] = s;
            }
            Deflate(w, n);
            double norm = Normalise(w, n);
            if (norm < 1e-300) break;
            double diff = 0;
            for (int i = 0; i < n; i++) diff += Math.Abs(w[i] - v[i]);
            v = w;
            if (diff < PowerTol) break;
        }

        // Fiedler value = Rayleigh quotient v^T L v / v^T v
        double num = 0, den = 0;
        for (int i = 0; i < n; i++)
        {
            double s = 0;
            for (int j = 0; j < n; j++) s += L[i, j] * v[j];
            num += v[i] * s;
            den += v[i] * v[i];
        }
        double lambda = den > 0 ? num / den : 0;

        var side = new bool[n];
        for (int i = 0; i < n; i++) side[i] = v[i] >= 0;

        return new FiedlerResult(side, v, lambda, $"{Ns} n={n}, lambda2={lambda:G6}");
    }

    private static void Deflate(double[] v, int n)
    {
        double mean = 0;
        for (int i = 0; i < n; i++) mean += v[i];
        mean /= n;
        for (int i = 0; i < n; i++) v[i] -= mean;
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
