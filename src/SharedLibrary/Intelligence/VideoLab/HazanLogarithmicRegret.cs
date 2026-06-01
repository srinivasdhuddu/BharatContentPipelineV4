using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record OnsResult(
    IReadOnlyList<double[]> Iterates,
    IReadOnlyList<double> Losses,
    double TotalLoss,
    string Reason);

/// <summary>
/// Online Newton Step (Hazan-Agarwal-Kale) for online convex optimisation
/// with alpha-exp-concave losses. Maintains an inverse-Hessian-style matrix
/// A_t = epsilon * I + sum_{s<=t} g_s g_s^T and updates via Newton step
/// y_{t+1} = x_t - (1/alpha) A_t^{-1} g_t followed by a generalised
/// projection (here we use a simple unconstrained / box-clip variant on R^d
/// for testing). Achieves O((1/alpha) d log T) logarithmic regret on
/// exp-concave losses — the headline result of Hazan's logarithmic-regret
/// paper.
/// </summary>
public static class HazanLogarithmicRegret
{
    private const string Ns = "VL.cog.ons";
    private const double Eps0 = 1e-3;

    public static OnsResult Play(
        double[] x0,
        Func<double[], (double loss, double[] grad)> oracle,
        int rounds,
        double alpha)
    {
        if (x0 is null) throw new ArgumentNullException(nameof(x0));
        if (oracle is null) throw new ArgumentNullException(nameof(oracle));
        if (x0.Length == 0) throw new ArgumentException("x0 must be non-empty.", nameof(x0));
        if (rounds <= 0) throw new ArgumentOutOfRangeException(nameof(rounds), "rounds must be positive.");
        if (!(alpha > 0)) throw new ArgumentOutOfRangeException(nameof(alpha), "alpha must be positive.");

        int d = x0.Length;
        var x = (double[])x0.Clone();
        // A = (1/eps) * I represented as A; we maintain A and invert when needed.
        var A = new double[d, d];
        for (int i = 0; i < d; i++) A[i, i] = Eps0;

        var iters = new double[rounds + 1][];
        iters[0] = (double[])x.Clone();
        var losses = new double[rounds];
        double total = 0;

        for (int t = 0; t < rounds; t++)
        {
            var (loss, g) = oracle(x);
            losses[t] = loss; total += loss;
            if (g is null || g.Length != d) throw new InvalidOperationException("oracle returned bad gradient.");

            // A += g g^T
            for (int i = 0; i < d; i++)
                for (int j = 0; j < d; j++)
                    A[i, j] += g[i] * g[j];

            // Solve A * step = g, then x <- x - (1/alpha) * step.
            var step = SolveLinear(A, g, d);
            for (int i = 0; i < d; i++) x[i] -= step[i] / alpha;
            iters[t + 1] = (double[])x.Clone();
        }

        return new OnsResult(iters, losses, total, $"{Ns} rounds={rounds}, d={d}, alpha={alpha:G6}, total={total:G6}");
    }

    private static double[] SolveLinear(double[,] A, double[] b, int d)
    {
        var M = new double[d, d + 1];
        for (int i = 0; i < d; i++)
        {
            for (int j = 0; j < d; j++) M[i, j] = A[i, j];
            M[i, d] = b[i];
        }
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
