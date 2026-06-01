using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record ConjugateGradientReport(
    IReadOnlyList<double> Solution,
    int Iterations,
    double FinalResidualNorm,
    bool Converged,
    string Reason);

/// <summary>
/// Conjugate-gradient solver for SPD linear systems A x = b (Hestenes-Stiefel 1952).
/// Iterates: r0 = b - A x0; p = r; for k:
///   alpha = (r^T r) / (p^T A p); x &lt;- x + alpha p; r_new = r - alpha A p;
///   beta = (r_new^T r_new) / (r^T r); p &lt;- r_new + beta p; r = r_new.
/// Convergence on SPD A: ||x_k - x*||_A &lt;= 2 ((sqrt(kappa)-1)/(sqrt(kappa)+1))^k ||x_0 - x*||_A.
/// </summary>
public static class ConjugateGradientSolver
{
    private const string Ns = "VL.cog.cg";

    public static ConjugateGradientReport Run(
        IReadOnlyList<double[]> A,
        double[] b,
        int maxIterations = 0,
        double tolerance = 1e-10)
    {
        if (A is null) throw new ArgumentNullException(nameof(A));
        if (b is null) throw new ArgumentNullException(nameof(b));
        int n = b.Length;
        if (n == 0) throw new ArgumentException("b is empty", nameof(b));
        if (A.Count != n) throw new ArgumentException("A row count != b length", nameof(A));
        for (int i = 0; i < n; i++)
            if (A[i] is null || A[i].Length != n)
                throw new ArgumentException($"A row {i} length != {n}", nameof(A));
        if (tolerance <= 0) throw new ArgumentOutOfRangeException(nameof(tolerance));
        if (maxIterations < 0) throw new ArgumentOutOfRangeException(nameof(maxIterations));
        if (maxIterations == 0) maxIterations = 10 * n;

        var x = new double[n];
        var r = new double[n];
        for (int i = 0; i < n; i++) r[i] = b[i]; // r0 = b - A * 0 = b
        var p = (double[])r.Clone();
        double rs = Dot(r, r);
        double bnorm = Math.Sqrt(Dot(b, b));
        if (bnorm == 0) bnorm = 1.0;

        int k;
        bool converged = false;
        for (k = 0; k < maxIterations; k++)
        {
            var Ap = Mul(A, p);
            double pAp = Dot(p, Ap);
            if (pAp <= 0) throw new InvalidOperationException($"{Ns}: A is not SPD (p^T A p <= 0).");
            double alpha = rs / pAp;
            for (int i = 0; i < n; i++) x[i] += alpha * p[i];
            for (int i = 0; i < n; i++) r[i] -= alpha * Ap[i];
            double rsNew = Dot(r, r);
            if (Math.Sqrt(rsNew) / bnorm <= tolerance) { converged = true; k++; break; }
            double beta = rsNew / rs;
            for (int i = 0; i < n; i++) p[i] = r[i] + beta * p[i];
            rs = rsNew;
        }

        return new ConjugateGradientReport(x, k, Math.Sqrt(Dot(r, r)), converged,
            $"{Ns}: n={n}, iters={k}, converged={converged}, tol={tolerance}.");
    }

    private static double Dot(double[] a, double[] b)
    {
        double s = 0;
        for (int i = 0; i < a.Length; i++) s += a[i] * b[i];
        return s;
    }

    private static double[] Mul(IReadOnlyList<double[]> A, double[] x)
    {
        int n = x.Length;
        var y = new double[n];
        for (int i = 0; i < n; i++)
        {
            double s = 0;
            var row = A[i];
            for (int j = 0; j < n; j++) s += row[j] * x[j];
            y[i] = s;
        }
        return y;
    }
}
