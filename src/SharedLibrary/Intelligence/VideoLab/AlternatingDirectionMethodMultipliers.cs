using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record AdmmResult(
    double[] X,
    double[] Z,
    double[] U,
    int Iters,
    double PrimalResidual,
    double DualResidual,
    string Reason);

/// <summary>
/// ADMM (Alternating Direction Method of Multipliers) for the canonical
/// L1-regularised least-squares (Lasso): minimise (1/2)||Ax-b||^2 + lambda||z||_1
/// subject to x = z. With splitting the updates are
///   x &lt;- (A^T A + rho I)^{-1} (A^T b + rho (z - u))
///   z &lt;- soft_threshold(x + u, lambda/rho)
///   u &lt;- u + x - z
/// Returns when ||x-z|| and rho||z-z_prev|| fall below tol or maxIter
/// reached. Standard Boyd-Parikh-Chu formulation.
/// </summary>
public static class AlternatingDirectionMethodMultipliers
{
    private const string Ns = "VL.cog.admm";

    public static AdmmResult SolveLasso(
        double[,] A, double[] b, double lambda, double rho = 1.0,
        int maxIter = 500, double tol = 1e-8)
    {
        if (A is null) throw new ArgumentNullException(nameof(A));
        if (b is null) throw new ArgumentNullException(nameof(b));
        int m = A.GetLength(0), n = A.GetLength(1);
        if (m == 0 || n == 0) throw new ArgumentException("A must be non-empty.", nameof(A));
        if (b.Length != m) throw new ArgumentException("b length mismatch.", nameof(b));
        if (!(lambda >= 0)) throw new ArgumentOutOfRangeException(nameof(lambda));
        if (!(rho > 0)) throw new ArgumentOutOfRangeException(nameof(rho));
        if (maxIter <= 0) throw new ArgumentOutOfRangeException(nameof(maxIter));
        if (!(tol > 0)) throw new ArgumentOutOfRangeException(nameof(tol));

        // Pre-factor: M = A^T A + rho I; precompute A^T b.
        var AtA = new double[n, n];
        var Atb = new double[n];
        for (int i = 0; i < n; i++)
            for (int j = 0; j < n; j++)
            {
                double s = 0; for (int k = 0; k < m; k++) s += A[k, i] * A[k, j];
                AtA[i, j] = s + (i == j ? rho : 0);
            }
        for (int i = 0; i < n; i++)
        {
            double s = 0; for (int k = 0; k < m; k++) s += A[k, i] * b[k];
            Atb[i] = s;
        }

        var x = new double[n];
        var z = new double[n];
        var u = new double[n];
        var zPrev = new double[n];
        int it = 0;
        double primal = 0, dual = 0;

        for (it = 0; it < maxIter; it++)
        {
            // x update: solve AtA x = Atb + rho (z - u).
            var rhs = new double[n];
            for (int i = 0; i < n; i++) rhs[i] = Atb[i] + rho * (z[i] - u[i]);
            x = SolveLinear(AtA, rhs, n);

            // z update: soft threshold.
            Array.Copy(z, zPrev, n);
            double thr = lambda / rho;
            for (int i = 0; i < n; i++)
            {
                double v = x[i] + u[i];
                if (v > thr) z[i] = v - thr;
                else if (v < -thr) z[i] = v + thr;
                else z[i] = 0;
            }

            // u update.
            for (int i = 0; i < n; i++) u[i] += x[i] - z[i];

            primal = 0; dual = 0;
            for (int i = 0; i < n; i++) { primal += (x[i] - z[i]) * (x[i] - z[i]); dual += (z[i] - zPrev[i]) * (z[i] - zPrev[i]); }
            primal = Math.Sqrt(primal);
            dual = rho * Math.Sqrt(dual);
            if (primal < tol && dual < tol) { it++; break; }
        }

        return new AdmmResult(x, z, u, it, primal, dual, $"{Ns} m={m}, n={n}, iters={it}, primal={primal:G6}, dual={dual:G6}");
    }

    private static double[] SolveLinear(double[,] A, double[] b, int d)
    {
        var M = new double[d, d + 1];
        for (int i = 0; i < d; i++) { for (int j = 0; j < d; j++) M[i, j] = A[i, j]; M[i, d] = b[i]; }
        for (int k = 0; k < d; k++)
        {
            int piv = k; double max = Math.Abs(M[k, k]);
            for (int i = k + 1; i < d; i++) if (Math.Abs(M[i, k]) > max) { max = Math.Abs(M[i, k]); piv = i; }
            if (piv != k) for (int j = 0; j <= d; j++) (M[k, j], M[piv, j]) = (M[piv, j], M[k, j]);
            if (M[k, k] == 0) M[k, k] = 1e-300;
            for (int i = k + 1; i < d; i++)
            {
                double f = M[i, k] / M[k, k];
                for (int j = k; j <= d; j++) M[i, j] -= f * M[k, j];
            }
        }
        var x = new double[d];
        for (int i = d - 1; i >= 0; i--)
        {
            double s = M[i, d];
            for (int j = i + 1; j < d; j++) s -= M[i, j] * x[j];
            x[i] = s / M[i, i];
        }
        return x;
    }
}
