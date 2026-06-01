using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record Exp3Result(
    IReadOnlyList<int> Arms,
    IReadOnlyList<double> Rewards,
    double TotalReward,
    IReadOnlyList<double[]> Distributions,
    string Reason);

/// <summary>
/// Exp3 algorithm for the adversarial multi-armed bandit. Observes only the
/// reward of the played arm. Uses exponential-weights with importance-
/// weighted reward estimator. With gamma = sqrt(K log K / T), regret is
/// O(sqrt(T K log K)) against the best fixed arm. Rewards in [0,1].
/// Deterministic given a seed for reproducibility.
/// </summary>
public static class Exp3AdversarialBandit
{
    private const string Ns = "VL.cog.exp3";

    public static Exp3Result Play(double[][] rewardMatrix, double gamma, int seed = 0)
    {
        if (rewardMatrix is null) throw new ArgumentNullException(nameof(rewardMatrix));
        if (rewardMatrix.Length == 0) throw new ArgumentException("rewardMatrix must be non-empty.", nameof(rewardMatrix));
        int K = rewardMatrix[0].Length;
        if (K == 0) throw new ArgumentException("arm count must be positive.", nameof(rewardMatrix));
        if (!(gamma > 0 && gamma <= 1)) throw new ArgumentOutOfRangeException(nameof(gamma), "gamma in (0,1].");
        for (int t = 0; t < rewardMatrix.Length; t++)
        {
            if (rewardMatrix[t] is null) throw new ArgumentException("reward row null.", nameof(rewardMatrix));
            if (rewardMatrix[t].Length != K) throw new ArgumentException("reward row width mismatch.", nameof(rewardMatrix));
            for (int i = 0; i < K; i++)
                if (rewardMatrix[t][i] < 0 || rewardMatrix[t][i] > 1)
                    throw new ArgumentOutOfRangeException(nameof(rewardMatrix), "rewards must be in [0,1].");
        }

        int T = rewardMatrix.Length;
        var rng = new Random(seed);
        var w = new double[K];
        for (int i = 0; i < K; i++) w[i] = 1.0;
        var arms = new int[T];
        var rewards = new double[T];
        var dists = new double[T][];
        double total = 0;

        for (int t = 0; t < T; t++)
        {
            double sumW = 0; for (int i = 0; i < K; i++) sumW += w[i];
            var p = new double[K];
            for (int i = 0; i < K; i++) p[i] = (1 - gamma) * (w[i] / sumW) + gamma / K;
            dists[t] = p;

            // Sample arm.
            double u = rng.NextDouble();
            double cum = 0; int chosen = K - 1;
            for (int i = 0; i < K; i++) { cum += p[i]; if (u <= cum) { chosen = i; break; } }
            arms[t] = chosen;
            double r = rewardMatrix[t][chosen];
            rewards[t] = r; total += r;

            // Importance-weighted reward estimate; update weight of chosen arm.
            double xHat = r / p[chosen];
            w[chosen] *= Math.Exp(gamma * xHat / K);
            // Renormalise weights periodically to avoid overflow.
            double maxW = 0; for (int i = 0; i < K; i++) if (w[i] > maxW) maxW = w[i];
            if (maxW > 1e100) for (int i = 0; i < K; i++) w[i] /= maxW;
        }

        return new Exp3Result(arms, rewards, total, dists, $"{Ns} T={T}, K={K}, gamma={gamma:G6}, total={total:G6}");
    }
}
