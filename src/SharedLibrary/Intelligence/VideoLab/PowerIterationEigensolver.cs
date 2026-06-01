using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record PowerIterationReport(
    IReadOnlyList<double> Eigenvector,
    double Eigenvalue,
    int Iterations,
    double FinalResidualNorm,
    bool Converged,
    string Reason);

/// <summary>
/// Power iteration for the dominant eigenpair of a square real matrix A.
/// v_{k+1} = A v_k / ||A v_k||;  lambda_k = v_k^T A v_k (Rayleigh quotient).
/// Convergence ratio per step: |lambda_2 / lambda_1|; assumes a unique dominant
/// eigenvalue with non-degenerate component in v_0.
/// </summary>
public static class PowerIterationEigensolver
{
    private const string Ns = "VL.cog.power";

    public static PowerIterationReport Run(
        IReadOnlyList<double[]> A,
        double[] initial = null,
        int maxIterations = 1000,
        double tolerance = 1e-10)
    {
        if (A is null) throw new ArgumentNullException(nameof(A));
        int n = A.Count;
        if (n == 0) throw new ArgumentException("A is empty", nameof(A));
        for (int i = 0; i < n; i++)
            if (A[i] is null || A[i].Length != n)
                throw new ArgumentException($"A row {i} length != {n}", nameof(A));
        if (maxIterations <= 0) throw new ArgumentOutOfRangeException(nameof(maxIterations));
        if (tolerance <= 0) throw new ArgumentOutOfRangeException(nameof(tolerance));

        var v = new double[n];
        if (initial is null)
            for (int i = 0; i < n; i++) v[i] = 1.0 / Math.Sqrt(n);
        else
        {
            if (initial.Length != n) throw new ArgumentException("initial length != n", nameof(initial));
            double norm0 = 0;
            for (int i = 0; i < n; i++) norm0 += initial[i] * initial[i];
            norm0 = Math.Sqrt(norm0);
            if (norm0 == 0) throw new ArgumentException("initial is zero", nameof(initial));
            for (int i = 0; i < n; i++) v[i] = initial[i] / norm0;
        }

        double lambda = 0;
        bool converged = false;
        int k;
        double resid = 0;
        for (k = 0; k < maxIterations; k++)
        {
            var Av = Mul(A, v);
            double norm = 0;
            for (int i = 0; i < n; i++) norm += Av[i] * Av[i];
            norm = Math.Sqrt(norm);
            if (norm == 0) throw new InvalidOperationException($"{Ns}: A v collapsed to zero.");
            for (int i = 0; i < n; i++) Av[i] /= norm;

            // Rayleigh quotient: v^T A v
            var AvNew = Mul(A, Av);
            double newLambda = 0;
            for (int i = 0; i < n; i++) newLambda += Av[i] * AvNew[i];

            // Residual: ||A v - lambda v||
            resid = 0;
            for (int i = 0; i < n; i++) { double d = AvNew[i] - newLambda * Av[i]; resid += d * d; }
            resid = Math.Sqrt(resid);

            v = Av;
            lambda = newLambda;
            if (resid <= tolerance) { converged = true; k++; break; }
        }

        return new PowerIterationReport(v, lambda, k, resid, converged,
            $"{Ns}: n={n}, iters={k}, lambda={lambda}, converged={converged}, tol={tolerance}.");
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
