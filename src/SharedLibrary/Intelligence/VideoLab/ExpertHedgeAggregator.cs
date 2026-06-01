using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record HedgeReport(
    IReadOnlyList<double> Weights,
    double TotalLoss,
    int Rounds,
    int Experts,
    string Reason);

/// <summary>
/// Hedge / Multiplicative-Weights expert algorithm (Freund-Schapire).
/// At round t, weight w_i^{t+1} = w_i^t * exp(-eta * loss_i^t), then renormalise.
/// Regret bound after T rounds with eta = sqrt(ln N / T):
///   sum_t loss_{p_t,t} - min_i sum_t loss_{i,t}  <=  sqrt(2 T ln N)
/// where p_t is the algorithm's distribution. Losses must lie in [0,1].
/// </summary>
public static class ExpertHedgeAggregator
{
    private const string Ns = "VL.cog.hedge";

    public static HedgeReport Run(
        int experts,
        IReadOnlyList<double[]> lossesPerRound,
        double eta)
    {
        if (experts <= 0) throw new ArgumentOutOfRangeException(nameof(experts));
        if (lossesPerRound is null) throw new ArgumentNullException(nameof(lossesPerRound));
        if (eta <= 0) throw new ArgumentOutOfRangeException(nameof(eta));
        for (int t = 0; t < lossesPerRound.Count; t++)
        {
            var l = lossesPerRound[t];
            if (l is null || l.Length != experts) throw new ArgumentException($"loss[{t}] length != experts.", nameof(lossesPerRound));
            for (int i = 0; i < experts; i++)
                if (l[i] < 0 || l[i] > 1) throw new ArgumentOutOfRangeException(nameof(lossesPerRound), $"loss[{t}][{i}]={l[i]} not in [0,1].");
        }

        var w = new double[experts];
        for (int i = 0; i < experts; i++) w[i] = 1.0 / experts;

        double totalLoss = 0;
        for (int t = 0; t < lossesPerRound.Count; t++)
        {
            var l = lossesPerRound[t];
            // Algorithm's expected loss = <p_t, l_t> with current normalised weights.
            double roundLoss = 0;
            for (int i = 0; i < experts; i++) roundLoss += w[i] * l[i];
            totalLoss += roundLoss;
            // Multiplicative update.
            double sum = 0;
            for (int i = 0; i < experts; i++) { w[i] = w[i] * Math.Exp(-eta * l[i]); sum += w[i]; }
            if (sum <= 0) throw new InvalidOperationException("weight mass collapsed; reduce eta.");
            for (int i = 0; i < experts; i++) w[i] /= sum;
        }

        return new HedgeReport(
            w,
            totalLoss,
            lossesPerRound.Count,
            experts,
            $"{Ns}: T={lossesPerRound.Count}, N={experts}, eta={eta}; regret <= sqrt(2 T ln N) at eta=sqrt(ln N / T).");
    }
}
