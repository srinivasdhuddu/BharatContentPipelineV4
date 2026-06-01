using System;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record CholeskyResult(
    double[,] L,
    string Reason);

/// <summary>
/// Cholesky decomposition for symmetric positive-definite matrices,
/// banded variant. Computes lower-triangular L such that A = L L^T,
/// only touching entries within the supplied half-bandwidth p so the
/// cost is O(n p^2) instead of O(n^3). Throws if A is not SPD.
/// </summary>
public static class CholeskyBanded
{
    private const string Ns = "VL.cog.chol";

    public static CholeskyResult Decompose(double[,] A, int halfBandwidth)
    {
        if (A is null) throw new ArgumentNullException(nameof(A));
        int n = A.GetLength(0);
        if (A.GetLength(1) != n) throw new ArgumentException("Square matrix required.", nameof(A));
        if (halfBandwidth < 0 || halfBandwidth >= n) throw new ArgumentOutOfRangeException(nameof(halfBandwidth));

        var L = new double[n, n];
        for (int i = 0; i < n; i++)
        {
            int kStart = Math.Max(0, i - halfBandwidth);
            for (int j = kStart; j <= i; j++)
            {
                double sum = A[i, j];
                int sStart = Math.Max(kStart, Math.Max(0, j - halfBandwidth));
                for (int k = sStart; k < j; k++) sum -= L[i, k] * L[j, k];
                if (i == j)
                {
                    if (sum <= 0) throw new InvalidOperationException("Matrix is not positive-definite.");
                    L[i, i] = Math.Sqrt(sum);
                }
                else
                {
                    L[i, j] = sum / L[j, j];
                }
            }
        }
        return new CholeskyResult(L, $"{Ns} n={n}, p={halfBandwidth}");
    }
}
