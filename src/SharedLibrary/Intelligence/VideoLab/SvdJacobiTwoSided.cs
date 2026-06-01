using System;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record SvdResult(
    double[] Singular,
    double[,] V,
    string Reason);

/// <summary>
/// Singular values via two-sided Jacobi on the symmetric matrix
/// A^T A, whose eigenvalues are the squared singular values of A.
/// We diagonalise A^T A using cyclic Jacobi rotations and return the
/// singular values (sqrt of eigenvalues, sorted descending) together
/// with the right singular vector matrix V.
/// </summary>
public static class SvdJacobiTwoSided
{
    private const string Ns = "VL.cog.svd";

    public static SvdResult Decompose(double[,] A, int maxSweeps = 50, double tol = 1e-12)
    {
        if (A is null) throw new ArgumentNullException(nameof(A));
        int m = A.GetLength(0), n = A.GetLength(1);
        // M = A^T A (n-by-n symmetric).
        var M = new double[n, n];
        for (int i = 0; i < n; i++)
            for (int j = 0; j < n; j++)
            {
                double s = 0;
                for (int k = 0; k < m; k++) s += A[k, i] * A[k, j];
                M[i, j] = s;
            }
        var V = new double[n, n];
        for (int i = 0; i < n; i++) V[i, i] = 1.0;

        for (int sweep = 0; sweep < maxSweeps; sweep++)
        {
            double off = 0;
            for (int p = 0; p < n - 1; p++) for (int q = p + 1; q < n; q++) off += M[p, q] * M[p, q];
            if (Math.Sqrt(off) < tol) break;

            for (int p = 0; p < n - 1; p++)
            {
                for (int q = p + 1; q < n; q++)
                {
                    double app = M[p, p], aqq = M[q, q], apq = M[p, q];
                    if (Math.Abs(apq) < 1e-30) continue;
                    double theta = (aqq - app) / (2.0 * apq);
                    double t = Math.Sign(theta) / (Math.Abs(theta) + Math.Sqrt(1 + theta * theta));
                    if (theta == 0) t = 1.0;
                    double c = 1.0 / Math.Sqrt(1 + t * t);
                    double s = t * c;
                    // Rotate rows/cols p,q of M.
                    for (int i = 0; i < n; i++)
                    {
                        double mip = M[i, p], miq = M[i, q];
                        M[i, p] = c * mip - s * miq;
                        M[i, q] = s * mip + c * miq;
                    }
                    for (int j = 0; j < n; j++)
                    {
                        double mpj = M[p, j], mqj = M[q, j];
                        M[p, j] = c * mpj - s * mqj;
                        M[q, j] = s * mpj + c * mqj;
                    }
                    for (int i = 0; i < n; i++)
                    {
                        double vip = V[i, p], viq = V[i, q];
                        V[i, p] = c * vip - s * viq;
                        V[i, q] = s * vip + c * viq;
                    }
                }
            }
        }

        var sigma = new double[n];
        for (int i = 0; i < n; i++) sigma[i] = Math.Sqrt(Math.Max(0, M[i, i]));
        Array.Sort(sigma, (a, b) => b.CompareTo(a));
        return new SvdResult(sigma, V, $"{Ns} m={m}, n={n}");
    }
}
