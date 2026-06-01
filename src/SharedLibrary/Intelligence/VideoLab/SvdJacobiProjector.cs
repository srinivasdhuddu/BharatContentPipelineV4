using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record SvdReport(
    IReadOnlyList<double[]> U,
    IReadOnlyList<double> Singular,
    IReadOnlyList<double[]> V,
    int Rows,
    int Cols,
    int Sweeps,
    string Reason);

/// <summary>
/// One-sided Jacobi SVD on a real m x n matrix A (m &gt;= n).
/// Repeatedly rotates pairs of columns of A (and accumulates V) until all
/// pairs are orthogonal (off-diagonal of A^T A driven below tolerance).
/// Final A holds U * Sigma column-wise; sigma_j = ||A[:,j]||, U[:,j] = A[:,j]/sigma_j.
/// Stable on small matrices; converges to machine precision.
/// </summary>
public static class SvdJacobiProjector
{
    private const string Ns = "VL.cog.svd";

    public static SvdReport Run(IReadOnlyList<double[]> matrix, double tolerance = 1e-12, int maxSweeps = 50)
    {
        if (matrix is null) throw new ArgumentNullException(nameof(matrix));
        int m = matrix.Count;
        if (m == 0) throw new ArgumentException("matrix is empty", nameof(matrix));
        int n = matrix[0].Length;
        if (n == 0) throw new ArgumentException("matrix has zero columns", nameof(matrix));
        if (m < n) throw new ArgumentException("requires m >= n", nameof(matrix));
        if (tolerance <= 0) throw new ArgumentOutOfRangeException(nameof(tolerance));
        if (maxSweeps <= 0) throw new ArgumentOutOfRangeException(nameof(maxSweeps));
        for (int i = 0; i < m; i++)
            if (matrix[i] is null || matrix[i].Length != n)
                throw new ArgumentException($"row {i} length != {n}", nameof(matrix));

        // Working copy A (m x n).
        var A = new double[m][];
        for (int i = 0; i < m; i++) { A[i] = new double[n]; for (int j = 0; j < n; j++) A[i][j] = matrix[i][j]; }
        // V = I_n.
        var V = new double[n][];
        for (int i = 0; i < n; i++) { V[i] = new double[n]; V[i][i] = 1.0; }

        int sweeps = 0;
        for (sweeps = 0; sweeps < maxSweeps; sweeps++)
        {
            double offMax = 0;
            for (int p = 0; p < n - 1; p++)
            {
                for (int q = p + 1; q < n; q++)
                {
                    double app = 0, aqq = 0, apq = 0;
                    for (int i = 0; i < m; i++)
                    {
                        app += A[i][p] * A[i][p];
                        aqq += A[i][q] * A[i][q];
                        apq += A[i][p] * A[i][q];
                    }
                    if (Math.Abs(apq) > offMax) offMax = Math.Abs(apq);
                    if (Math.Abs(apq) <= tolerance * Math.Sqrt(app * aqq + 1e-300)) continue;

                    double tau = (aqq - app) / (2.0 * apq);
                    double t = (tau >= 0)
                        ? 1.0 / (tau + Math.Sqrt(1 + tau * tau))
                        : 1.0 / (tau - Math.Sqrt(1 + tau * tau));
                    double c = 1.0 / Math.Sqrt(1 + t * t);
                    double s = t * c;

                    for (int i = 0; i < m; i++)
                    {
                        double aip = A[i][p], aiq = A[i][q];
                        A[i][p] = c * aip - s * aiq;
                        A[i][q] = s * aip + c * aiq;
                    }
                    for (int i = 0; i < n; i++)
                    {
                        double vip = V[i][p], viq = V[i][q];
                        V[i][p] = c * vip - s * viq;
                        V[i][q] = s * vip + c * viq;
                    }
                }
            }
            if (offMax <= tolerance) { sweeps++; break; }
        }

        // Read out singular values and U.
        var sigma = new double[n];
        var U = new double[m][];
        for (int i = 0; i < m; i++) U[i] = new double[n];
        for (int j = 0; j < n; j++)
        {
            double s2 = 0;
            for (int i = 0; i < m; i++) s2 += A[i][j] * A[i][j];
            double s = Math.Sqrt(s2);
            sigma[j] = s;
            if (s > 0)
                for (int i = 0; i < m; i++) U[i][j] = A[i][j] / s;
        }

        return new SvdReport(U, sigma, V, m, n, sweeps,
            $"{Ns}: m={m}, n={n}, sweeps={sweeps}, tol={tolerance}; one-sided Jacobi.");
    }
}
