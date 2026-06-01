using System;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record RandomizedResponseResult(
    int[] Responses,
    double DebiasedFraction,
    string Reason);

/// <summary>
/// Warner's randomized-response protocol with eps-local DP. Each
/// individual answers truthfully with probability
///     p = exp(eps) / (exp(eps) + 1)
/// and flips otherwise. The privacy loss for any pair of bit-valued
/// inputs is bounded by eps. The aggregator debiases the empirical
/// mean of responses r as
///     hat{p}_true = (r - (1 - p)) / (2p - 1).
/// </summary>
public static class RandomizedResponse
{
    private const string Ns = "VL.cog.rr";

    public static RandomizedResponseResult Run(int[] truth, double epsilon, int seed)
    {
        if (truth is null) throw new ArgumentNullException(nameof(truth));
        if (epsilon <= 0) throw new ArgumentOutOfRangeException(nameof(epsilon));
        for (int i = 0; i < truth.Length; i++) if (truth[i] != 0 && truth[i] != 1) throw new ArgumentOutOfRangeException(nameof(truth));

        double p = Math.Exp(epsilon) / (Math.Exp(epsilon) + 1.0);
        var rng = new Random(seed);
        var responses = new int[truth.Length];
        int sum = 0;
        for (int i = 0; i < truth.Length; i++)
        {
            bool keep = rng.NextDouble() < p;
            responses[i] = keep ? truth[i] : 1 - truth[i];
            sum += responses[i];
        }
        double meanResponse = truth.Length > 0 ? (double)sum / truth.Length : 0.0;
        double debiased = (2 * p - 1) != 0 ? (meanResponse - (1 - p)) / (2 * p - 1) : 0.0;
        return new RandomizedResponseResult(responses, debiased, $"{Ns} eps={epsilon}, p={p:F4}, n={truth.Length}");
    }
}
