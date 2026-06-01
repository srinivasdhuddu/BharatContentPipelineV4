using System;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record StationaryDistributionResult(
    double[] Pi,
    int Iters,
    double Residual,
    string Reason);

/// <summary>
/// Stationary distribution of a finite-state irreducible Markov chain
/// given its row-stochastic transition matrix P. Uses the power method on
/// pi_{t+1} = pi_t P starting from a uniform distribution; converges
/// geometrically at rate |lambda_2| (second-largest eigenvalue modulus).
/// Returns the unique left eigenvector pi with sum 1.
/// </summary>
public static class MarkovChainStationary
{
    private const string Ns = "VL.cog.markov";

    public static StationaryDistributionResult Solve(double[,] P, int maxIter = 10000, double tol = 1e-12)
    {
        if (P is null) throw new ArgumentNullException(nameof(P));
        int n = P.GetLength(0);
        if (n == 0 || P.GetLength(1) != n) throw new ArgumentException("P must be square non-empty.", nameof(P));
        if (maxIter <= 0) throw new ArgumentOutOfRangeException(nameof(maxIter));
        if (!(tol > 0)) throw new ArgumentOutOfRangeException(nameof(tol));
        for (int i = 0; i < n; i++)
        {
            double s = 0;
            for (int j = 0; j < n; j++) { if (!(P[i, j] >= 0)) throw new ArgumentOutOfRangeException(nameof(P), "non-negative required."); s += P[i, j]; }
            if (Math.Abs(s - 1.0) > 1e-9) throw new ArgumentException("rows of P must sum to 1.", nameof(P));
        }

        var pi = new double[n];
        for (int i = 0; i < n; i++) pi[i] = 1.0 / n;
        var next = new double[n];
        int it = 0;
        double res = 0;
        for (it = 0; it < maxIter; it++)
        {
            for (int j = 0; j < n; j++)
            {
                double s = 0;
                for (int i = 0; i < n; i++) s += pi[i] * P[i, j];
                next[j] = s;
            }
            res = 0;
            for (int i = 0; i < n; i++) { double d = next[i] - pi[i]; res += d * d; }
            res = Math.Sqrt(res);
            (pi, next) = (next, pi);
            if (res < tol) { it++; break; }
        }
        return new StationaryDistributionResult(pi, it, res, $"{Ns} n={n}, iters={it}, residual={res:G6}");
    }
}
