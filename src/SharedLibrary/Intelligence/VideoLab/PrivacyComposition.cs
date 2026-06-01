using System;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record CompositionResult(
    double TotalEpsilon,
    double TotalDelta,
    string Regime,
    string Reason);

/// <summary>
/// Composition theorems for (eps, delta)-differential privacy. Given k
/// mechanisms each (eps, delta)-DP, basic (sequential) composition gives
///     (k * eps, k * delta).
/// Advanced composition (Dwork-Rothblum-Vadhan 2010): for any
/// delta' &gt; 0,
///     eps_total = sqrt(2 k ln(1/delta')) * eps + k * eps * (exp(eps) - 1),
///     delta_total = k * delta + delta'.
/// The function returns whichever regime is tighter.
/// </summary>
public static class PrivacyComposition
{
    private const string Ns = "VL.cog.dp-comp";

    public static CompositionResult Compose(double epsilon, double delta, int k, double deltaPrime)
    {
        if (epsilon <= 0) throw new ArgumentOutOfRangeException(nameof(epsilon));
        if (delta < 0 || delta >= 1) throw new ArgumentOutOfRangeException(nameof(delta));
        if (k <= 0) throw new ArgumentOutOfRangeException(nameof(k));
        if (deltaPrime <= 0 || deltaPrime >= 1) throw new ArgumentOutOfRangeException(nameof(deltaPrime));

        double basicEps = k * epsilon;
        double basicDelta = k * delta;

        double advEps = Math.Sqrt(2.0 * k * Math.Log(1.0 / deltaPrime)) * epsilon
                      + k * epsilon * (Math.Exp(epsilon) - 1.0);
        double advDelta = k * delta + deltaPrime;

        if (advEps < basicEps)
            return new CompositionResult(advEps, advDelta, "advanced", $"{Ns} k={k}, eps={epsilon}, regime=advanced");
        return new CompositionResult(basicEps, basicDelta, "basic", $"{Ns} k={k}, eps={epsilon}, regime=basic");
    }
}
