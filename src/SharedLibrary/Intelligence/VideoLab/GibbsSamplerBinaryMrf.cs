using System;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record GibbsSampleResult(
    int[] FinalState,
    double[] EmpiricalMean,
    int Sweeps,
    string Reason);

/// <summary>
/// Gibbs sampler for a binary pairwise Markov random field on n sites
/// with state space {0,1}^n and energy
///   E(x) = -sum_i h_i x_i - sum_{i&lt;j} J_{ij} x_i x_j.
/// Single-site update samples x_i from its conditional Bernoulli
/// p(x_i = 1 | x_{-i}) = sigmoid(h_i + sum_{j != i} J_{ij} x_j).
/// Returns the empirical sample mean over the second half of sweeps
/// (burn-in dropped) and the final state. Deterministic via seeded RNG.
/// </summary>
public static class GibbsSamplerBinaryMrf
{
    private const string Ns = "VL.cog.gibbsmrf";

    public static GibbsSampleResult Sample(double[] h, double[,] J, int sweeps, int seed = 0)
    {
        if (h is null) throw new ArgumentNullException(nameof(h));
        if (J is null) throw new ArgumentNullException(nameof(J));
        int n = h.Length;
        if (n == 0) throw new ArgumentException("h must be non-empty.", nameof(h));
        if (J.GetLength(0) != n || J.GetLength(1) != n) throw new ArgumentException("J must be n x n.", nameof(J));
        if (sweeps <= 0) throw new ArgumentOutOfRangeException(nameof(sweeps));

        var rng = new Random(seed);
        var x = new int[n];
        var sumX = new double[n];
        int burn = sweeps / 2;
        int sampleCount = 0;
        for (int t = 0; t < sweeps; t++)
        {
            for (int i = 0; i < n; i++)
            {
                double field = h[i];
                for (int j = 0; j < n; j++) if (j != i) field += J[i, j] * x[j];
                double p = 1.0 / (1.0 + Math.Exp(-field));
                x[i] = rng.NextDouble() < p ? 1 : 0;
            }
            if (t >= burn)
            {
                for (int i = 0; i < n; i++) sumX[i] += x[i];
                sampleCount++;
            }
        }
        var mean = new double[n];
        for (int i = 0; i < n; i++) mean[i] = sampleCount > 0 ? sumX[i] / sampleCount : 0;
        return new GibbsSampleResult(x, mean, sweeps, $"{Ns} n={n}, sweeps={sweeps}, burn={burn}");
    }
}
