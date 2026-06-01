using System;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record QrDecompositionResult(
    double[,] Q,
    double[,] R,
    string Reason);

/// <summary>
/// Householder QR factorisation. For an m-by-n real matrix A with
/// m &gt;= n, computes orthogonal Q (m-by-m) and upper-triangular R
/// (m-by-n) such that A = Q R. Each Householder reflector
/// H_k = I - 2 v v^T / (v^T v) zeroes the sub-diagonal of column k.
/// </summary>
public static class QrHouseholderDecomp
{
    private const string Ns = "VL.cog.qr";

    public static QrDecompositionResult Decompose(double[,] A)
    {
        if (A is null) throw new ArgumentNullException(nameof(A));
        int m = A.GetLength(0), n = A.GetLength(1);
        if (m < n) throw new ArgumentException("Requires m >= n.", nameof(A));

        var R = (double[,])A.Clone();
        var Q = new double[m, m];
        for (int i = 0; i < m; i++) Q[i, i] = 1.0;

        for (int k = 0; k < n; k++)
        {
            double normSq = 0;
            for (int i = k; i < m; i++) normSq += R[i, k] * R[i, k];
            double norm = Math.Sqrt(normSq);
            if (norm < 1e-14) continue;

            double sign = R[k, k] >= 0 ? 1.0 : -1.0;
            var v = new double[m];
            v[k] = R[k, k] + sign * norm;
            for (int i = k + 1; i < m; i++) v[i] = R[i, k];
            double vNormSq = 0;
            for (int i = k; i < m; i++) vNormSq += v[i] * v[i];
            if (vNormSq < 1e-30) continue;

            // R := H_k R
            for (int j = k; j < n; j++)
            {
                double dot = 0;
                for (int i = k; i < m; i++) dot += v[i] * R[i, j];
                double coef = 2.0 * dot / vNormSq;
                for (int i = k; i < m; i++) R[i, j] -= coef * v[i];
            }
            // Q := Q H_k
            for (int i = 0; i < m; i++)
            {
                double dot = 0;
                for (int j = k; j < m; j++) dot += Q[i, j] * v[j];
                double coef = 2.0 * dot / vNormSq;
                for (int j = k; j < m; j++) Q[i, j] -= coef * v[j];
            }
        }
        return new QrDecompositionResult(Q, R, $"{Ns} m={m}, n={n}");
    }
}
