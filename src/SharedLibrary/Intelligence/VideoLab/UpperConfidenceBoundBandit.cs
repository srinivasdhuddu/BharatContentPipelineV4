using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record Ucb1Report(
    IReadOnlyList<int> Pulls,
    IReadOnlyList<double> EmpiricalMeans,
    IReadOnlyList<int> ChoiceTrace,
    int Horizon,
    string Reason);

/// <summary>
/// UCB1 multi-armed bandit (Auer-Cesa-Bianchi-Fischer 2002).
/// At step t, pull arm i maximising  mu_hat_i + sqrt(2 ln t / n_i).
/// Initialisation: pull each arm once. Rewards must lie in [0,1].
/// Expected regret after T pulls: O(sum_{i: Delta_i > 0} ln T / Delta_i).
/// Caller supplies a deterministic reward stream per arm (rewards[i][k] is the k-th
/// reward observed for arm i, in pull order).
/// </summary>
public static class UpperConfidenceBoundBandit
{
    private const string Ns = "VL.cog.ucb1";

    public static Ucb1Report Run(int armCount, int horizon, IReadOnlyList<IReadOnlyList<double>> rewardStreams)
    {
        if (armCount <= 0) throw new ArgumentOutOfRangeException(nameof(armCount));
        if (horizon < armCount) throw new ArgumentOutOfRangeException(nameof(horizon), "horizon must be >= armCount.");
        if (rewardStreams is null) throw new ArgumentNullException(nameof(rewardStreams));
        if (rewardStreams.Count != armCount) throw new ArgumentException("rewardStreams length != armCount.", nameof(rewardStreams));
        for (int i = 0; i < armCount; i++)
        {
            if (rewardStreams[i] is null) throw new ArgumentException($"rewardStreams[{i}] null", nameof(rewardStreams));
            for (int k = 0; k < rewardStreams[i].Count; k++)
                if (rewardStreams[i][k] < 0 || rewardStreams[i][k] > 1)
                    throw new ArgumentOutOfRangeException(nameof(rewardStreams), $"reward[{i}][{k}] not in [0,1].");
        }

        var pulls = new int[armCount];
        var sums = new double[armCount];
        var trace = new int[horizon];

        // Initial sweep: one pull per arm.
        for (int i = 0; i < armCount; i++)
        {
            if (pulls[i] >= rewardStreams[i].Count) throw new ArgumentException($"reward stream for arm {i} too short for init pull.", nameof(rewardStreams));
            sums[i] += rewardStreams[i][pulls[i]];
            pulls[i]++;
            trace[i] = i;
        }

        for (int t = armCount; t < horizon; t++)
        {
            int chosen = 0;
            double bestScore = double.NegativeInfinity;
            for (int i = 0; i < armCount; i++)
            {
                double mu = sums[i] / pulls[i];
                double bonus = Math.Sqrt(2.0 * Math.Log(t) / pulls[i]);
                double score = mu + bonus;
                if (score > bestScore || (score == bestScore && i < chosen))
                {
                    bestScore = score;
                    chosen = i;
                }
            }
            if (pulls[chosen] >= rewardStreams[chosen].Count)
                throw new ArgumentException($"reward stream for arm {chosen} exhausted at t={t}.", nameof(rewardStreams));
            sums[chosen] += rewardStreams[chosen][pulls[chosen]];
            pulls[chosen]++;
            trace[t] = chosen;
        }

        var means = new double[armCount];
        for (int i = 0; i < armCount; i++) means[i] = pulls[i] > 0 ? sums[i] / pulls[i] : 0;

        return new Ucb1Report(
            pulls,
            means,
            trace,
            horizon,
            $"{Ns}: K={armCount}, T={horizon}; expected regret = O(sum_i ln T / Delta_i).");
    }
}
