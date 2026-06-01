using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record QrReport(
    IReadOnlyList<double[]> Q,
    IReadOnlyList<double[]> R,
    int Rows,
    int Cols,
    string Reason);

/// <summary>
/// Householder QR factorisation of a real m x n matrix A (m &gt;= n).
/// Produces Q (m x m, orthogonal) and R (m x n, upper triangular) with A = Q R.
/// Each step builds reflector H = I - 2 v v^T / (v^T v) zeroing sub-diagonal of column k.
/// </summary>
public static class QrHouseholderProjector
{
    private const string Ns = "VL.cog.qr";

    public static QrReport Run(IReadOnlyList<double[]> matrix)
    {
        if (matrix is null) throw new ArgumentNullException(nameof(matrix));
        int m = matrix.Count;
        if (m == 0) throw new ArgumentException("matrix is empty", nameof(matrix));
        int n = matrix[0].Length;
        if (n == 0) throw new ArgumentException("matrix has zero columns", nameof(matrix));
        if (m < n) throw new ArgumentException("requires m >= n", nameof(matrix));
        for (int i = 0; i < m; i++)
            if (matrix[i] is null || matrix[i].Length != n)
                throw new ArgumentException($"row {i} length != {n}", nameof(matrix));

        // R starts as a copy of A; Q starts as I_m.
        var R = new double[m][];
        for (int i = 0; i < m; i++) { R[i] = new double[n]; for (int j = 0; j < n; j++) R[i][j] = matrix[i][j]; }
        var Q = new double[m][];
        for (int i = 0; i < m; i++) { Q[i] = new double[m]; Q[i][i] = 1.0; }

        for (int k = 0; k < n && k < m - 1; k++)
        {
            // x = R[k:m, k]
            int len = m - k;
            var v = new double[len];
            double norm2 = 0;
            for (int i = 0; i < len; i++) { v[i] = R[k + i][k]; norm2 += v[i] * v[i]; }
            double alpha = (v[0] >= 0) ? -Math.Sqrt(norm2) : Math.Sqrt(norm2); // sign for stability
            v[0] -= alpha;
            double vnorm2 = 0;
            for (int i = 0; i < len; i++) vnorm2 += v[i] * v[i];
            if (vnorm2 < 1e-30) continue; // already triangular for this column

            double inv = 2.0 / vnorm2;

            // Apply H to R: R[k:, :] -= inv * v (v^T R[k:, :])
            for (int j = k; j < n; j++)
            {
                double dot = 0;
                for (int i = 0; i < len; i++) dot += v[i] * R[k + i][j];
                double factor = inv * dot;
                for (int i = 0; i < len; i++) R[k + i][j] -= factor * v[i];
            }

            // Apply H from the right of Q: Q[:, k:] -= inv * (Q[:, k:] v) v^T
            for (int i = 0; i < m; i++)
            {
                double dot = 0;
                for (int j = 0; j < len; j++) dot += Q[i][k + j] * v[j];
                double factor = inv * dot;
                for (int j = 0; j < len; j++) Q[i][k + j] -= factor * v[j];
            }
        }

        return new QrReport(Q, R, m, n,
            $"{Ns}: m={m}, n={n}; Householder reflectors, A = Q R, Q orthogonal.");
    }
}
