using System;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record LuDecompositionResult(
    double[,] L,
    double[,] U,
    int[] Pivot,
    int Sign,
    string Reason);

/// <summary>
/// LU decomposition with partial (row) pivoting: PA = LU. L is unit
/// lower-triangular, U is upper-triangular, P is encoded as a row
/// permutation index array. Sign tracks the parity of swaps for use
/// in determinant computation, det(A) = sign * prod(diag(U)).
/// </summary>
public static class LuPartialPivoting
{
    private const string Ns = "VL.cog.lu";

    public static LuDecompositionResult Decompose(double[,] A)
    {
        if (A is null) throw new ArgumentNullException(nameof(A));
        int n = A.GetLength(0);
        if (A.GetLength(1) != n) throw new ArgumentException("Square matrix required.", nameof(A));

        var U = (double[,])A.Clone();
        var L = new double[n, n];
        var P = new int[n];
        for (int i = 0; i < n; i++) P[i] = i;
        int sign = 1;

        for (int k = 0; k < n; k++)
        {
            // Find pivot row.
            int piv = k;
            double max = Math.Abs(U[k, k]);
            for (int i = k + 1; i < n; i++)
            {
                if (Math.Abs(U[i, k]) > max) { max = Math.Abs(U[i, k]); piv = i; }
            }
            if (max < 1e-14) throw new InvalidOperationException("Matrix is singular.");
            if (piv != k)
            {
                for (int j = 0; j < n; j++) (U[k, j], U[piv, j]) = (U[piv, j], U[k, j]);
                for (int j = 0; j < k; j++) (L[k, j], L[piv, j]) = (L[piv, j], L[k, j]);
                (P[k], P[piv]) = (P[piv], P[k]);
                sign = -sign;
            }
            L[k, k] = 1.0;
            for (int i = k + 1; i < n; i++)
            {
                double m = U[i, k] / U[k, k];
                L[i, k] = m;
                for (int j = k; j < n; j++) U[i, j] -= m * U[k, j];
            }
        }
        return new LuDecompositionResult(L, U, P, sign, $"{Ns} n={n}");
    }
}
