using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record FtrlResult(
    IReadOnlyList<double[]> Plays,
    IReadOnlyList<double> Losses,
    double TotalLoss,
    string Reason);

/// <summary>
/// Follow-The-Regularised-Leader (FTRL) for prediction with expert advice
/// over the simplex. With entropic regulariser R(p) = sum p_i log p_i and
/// learning rate eta, FTRL is equivalent to the multiplicative-weights /
/// Hedge update p_{t+1,i} ∝ exp(-eta * cumLoss_i). Achieves regret
/// O(sqrt(T log K)) against the best fixed expert with eta = sqrt(log K / T).
/// </summary>
public static class FollowTheRegularisedLeader
{
    private const string Ns = "VL.cog.ftrl";

    public static FtrlResult Play(double[][] losses, double eta)
    {
        if (losses is null) throw new ArgumentNullException(nameof(losses));
        if (losses.Length == 0) throw new ArgumentException("losses must be non-empty.", nameof(losses));
        if (!(eta > 0)) throw new ArgumentOutOfRangeException(nameof(eta), "eta must be positive.");
        int K = losses[0].Length;
        if (K == 0) throw new ArgumentException("expert count must be positive.", nameof(losses));
        for (int t = 0; t < losses.Length; t++)
        {
            if (losses[t] is null) throw new ArgumentException("loss row null.", nameof(losses));
            if (losses[t].Length != K) throw new ArgumentException("loss row width mismatch.", nameof(losses));
        }

        int T = losses.Length;
        var cum = new double[K];
        var plays = new double[T][];
        var perRound = new double[T];
        double total = 0;

        for (int t = 0; t < T; t++)
        {
            // Compute p_t ∝ exp(-eta * cum) with log-sum-exp stabilisation.
            double maxNeg = double.NegativeInfinity;
            for (int i = 0; i < K; i++) { double e = -eta * cum[i]; if (e > maxNeg) maxNeg = e; }
            var p = new double[K];
            double Z = 0;
            for (int i = 0; i < K; i++) { p[i] = Math.Exp(-eta * cum[i] - maxNeg); Z += p[i]; }
            for (int i = 0; i < K; i++) p[i] /= Z;
            plays[t] = p;

            // Loss observed: dot product with played distribution.
            double l = 0;
            for (int i = 0; i < K; i++) l += p[i] * losses[t][i];
            perRound[t] = l; total += l;

            for (int i = 0; i < K; i++) cum[i] += losses[t][i];
        }

        return new FtrlResult(plays, perRound, total, $"{Ns} T={T}, K={K}, eta={eta:G6}, total={total:G6}");
    }
}
