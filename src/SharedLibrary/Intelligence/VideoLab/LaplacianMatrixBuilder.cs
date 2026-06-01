using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record LaplacianMatrices(
    double[,] Combinatorial,
    double[,] Normalised,
    IReadOnlyList<double> Degrees,
    string Reason);

/// <summary>
/// Constructs the combinatorial Laplacian L = D - W and the symmetric
/// normalised Laplacian L_sym = I - D^{-1/2} W D^{-1/2} from a non-negative
/// symmetric weight matrix W. Isolated vertices (zero degree) keep their
/// row/column zero in L_sym (1 on diagonal). Both are PSD; smallest
/// eigenvalue is 0 with eigenvector 1 (or D^{1/2} 1 for L_sym).
/// </summary>
public static class LaplacianMatrixBuilder
{
    private const string Ns = "VL.cog.lap";

    public static LaplacianMatrices Build(double[,] weights)
    {
        if (weights is null) throw new ArgumentNullException(nameof(weights));
        int n = weights.GetLength(0);
        if (weights.GetLength(1) != n) throw new ArgumentException("weights must be square.", nameof(weights));
        if (n == 0) throw new ArgumentException("weights must be non-empty.", nameof(weights));
        for (int i = 0; i < n; i++)
            for (int j = 0; j < n; j++)
            {
                if (weights[i, j] < 0) throw new ArgumentOutOfRangeException(nameof(weights), "weights must be non-negative.");
                if (Math.Abs(weights[i, j] - weights[j, i]) > 1e-12) throw new ArgumentException("weights must be symmetric.", nameof(weights));
            }

        var deg = new double[n];
        for (int i = 0; i < n; i++)
        {
            double s = 0;
            for (int j = 0; j < n; j++) if (i != j) s += weights[i, j];
            deg[i] = s;
        }

        var L = new double[n, n];
        for (int i = 0; i < n; i++)
            for (int j = 0; j < n; j++)
                L[i, j] = (i == j) ? deg[i] : -weights[i, j];

        var Lsym = new double[n, n];
        for (int i = 0; i < n; i++)
        {
            double di = deg[i] > 0 ? 1.0 / Math.Sqrt(deg[i]) : 0.0;
            for (int j = 0; j < n; j++)
            {
                double dj = deg[j] > 0 ? 1.0 / Math.Sqrt(deg[j]) : 0.0;
                if (i == j) Lsym[i, j] = deg[i] > 0 ? 1.0 : 1.0; // isolated keeps 1 on diag
                else Lsym[i, j] = -di * dj * weights[i, j];
            }
        }

        return new LaplacianMatrices(L, Lsym, deg, $"{Ns} n={n}");
    }
}
