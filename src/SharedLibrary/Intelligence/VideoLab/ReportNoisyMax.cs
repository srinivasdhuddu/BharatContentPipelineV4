using System;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record NoisyMaxResult(
    int SelectedIndex,
    double[] NoisyScores,
    string Reason);

/// <summary>
/// Report-Noisy-Max selection mechanism: given utility scores q_i with
/// L1-sensitivity bounded by Delta, releasing
///     argmax_i (q_i + Lap(Delta / eps))
/// satisfies eps-differential privacy. Laplace noise is generated via
/// the inverse-CDF transform on the standard uniform.
/// </summary>
public static class ReportNoisyMax
{
    private const string Ns = "VL.cog.rnm";

    public static NoisyMaxResult Select(double[] scores, double sensitivity, double epsilon, int seed)
    {
        if (scores is null) throw new ArgumentNullException(nameof(scores));
        if (scores.Length == 0) throw new ArgumentException("scores empty.", nameof(scores));
        if (sensitivity <= 0) throw new ArgumentOutOfRangeException(nameof(sensitivity));
        if (epsilon <= 0) throw new ArgumentOutOfRangeException(nameof(epsilon));

        double scale = sensitivity / epsilon;
        var rng = new Random(seed);
        var noisy = new double[scores.Length];
        int argmax = 0;
        for (int i = 0; i < scores.Length; i++)
        {
            double u = rng.NextDouble() - 0.5;
            double lap = -scale * Math.Sign(u) * Math.Log(1.0 - 2.0 * Math.Abs(u));
            noisy[i] = scores[i] + lap;
            if (noisy[i] > noisy[argmax]) argmax = i;
        }
        return new NoisyMaxResult(argmax, noisy, $"{Ns} eps={epsilon}, n={scores.Length}, scale={scale:F4}");
    }
}
