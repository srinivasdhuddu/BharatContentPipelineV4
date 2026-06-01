using System;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record GaussianMechanismResult(
    double NoisyAnswer,
    double Sigma,
    string Reason);

/// <summary>
/// Gaussian mechanism for (eps, delta)-differential privacy. Given a
/// real-valued query with L2-sensitivity Delta, releasing
/// q(x) + N(0, sigma^2) preserves (eps, delta)-DP whenever
///     sigma &gt;= sqrt(2 ln(1.25 / delta)) * Delta / eps.
/// Noise is drawn via Box-Muller from a deterministic seed.
/// </summary>
public static class GaussianMechanism
{
    private const string Ns = "VL.cog.gauss-mech";

    public static double RequiredSigma(double l2Sensitivity, double epsilon, double delta)
    {
        if (l2Sensitivity <= 0) throw new ArgumentOutOfRangeException(nameof(l2Sensitivity));
        if (epsilon <= 0) throw new ArgumentOutOfRangeException(nameof(epsilon));
        if (delta <= 0 || delta >= 1) throw new ArgumentOutOfRangeException(nameof(delta));
        return Math.Sqrt(2.0 * Math.Log(1.25 / delta)) * l2Sensitivity / epsilon;
    }

    public static GaussianMechanismResult Release(double trueAnswer, double l2Sensitivity, double epsilon, double delta, int seed)
    {
        double sigma = RequiredSigma(l2Sensitivity, epsilon, delta);
        var rng = new Random(seed);
        // Box-Muller
        double u1 = 1.0 - rng.NextDouble();
        double u2 = 1.0 - rng.NextDouble();
        double z = Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2.0 * Math.PI * u2);
        double noisy = trueAnswer + sigma * z;
        return new GaussianMechanismResult(noisy, sigma, $"{Ns} eps={epsilon}, delta={delta}, sigma={sigma:F4}");
    }
}
