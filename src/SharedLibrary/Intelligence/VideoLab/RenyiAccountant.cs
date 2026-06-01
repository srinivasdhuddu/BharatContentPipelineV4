using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record RdpStep(double Sigma, int SubsamplingDenominator);

public sealed record RdpReport(
    double Alpha,
    double TotalRdp,
    double EpsilonAtDelta,
    double Delta,
    string Reason);

/// <summary>
/// Renyi-DP accountant for the Gaussian mechanism with Poisson subsampling.
/// Per-step RDP at order alpha for sigma noise:
///   eps_alpha(step) = alpha / (2 * sigma^2)
/// Without subsampling, composition is additive: total = sum of per-step.
/// With Poisson subsampling rate q = 1/N, an upper bound (Mironov 2017 / Wang-Balle-Kasiviswanathan):
///   eps_alpha &lt;= q^2 * alpha / sigma^2 (good for q -&gt; 0).
/// Convert to (eps, delta)-DP at delta:
///   eps = total + log(1/delta) / (alpha - 1).
/// Pure projection: alpha &gt; 1 chosen by caller.
/// </summary>
public static class RenyiAccountant
{
    private const string Ns = "VL.cog.rdp";

    public static RdpReport Account(
        IReadOnlyList<RdpStep> steps,
        double alpha,
        double delta)
    {
        if (steps is null) throw new ArgumentNullException(nameof(steps));
        if (steps.Count == 0) throw new ArgumentException("steps must be non-empty.", nameof(steps));
        if (!double.IsFinite(alpha) || alpha <= 1.0)
            throw new ArgumentOutOfRangeException(nameof(alpha), "alpha must be > 1.");
        if (!double.IsFinite(delta) || delta <= 0 || delta >= 1)
            throw new ArgumentOutOfRangeException(nameof(delta), "delta must be in (0,1).");

        double total = 0;
        foreach (var s in steps)
        {
            if (!double.IsFinite(s.Sigma) || s.Sigma <= 0)
                throw new ArgumentOutOfRangeException(nameof(steps), "sigma must be > 0.");
            if (s.SubsamplingDenominator < 1)
                throw new ArgumentOutOfRangeException(nameof(steps), "SubsamplingDenominator must be >= 1.");

            double per;
            if (s.SubsamplingDenominator == 1)
            {
                // Gaussian RDP without subsampling: alpha / (2 sigma^2).
                per = alpha / (2.0 * s.Sigma * s.Sigma);
            }
            else
            {
                // Poisson-subsampled Gaussian RDP upper bound for q -> 0:
                // eps_alpha &lt;= q^2 * alpha / sigma^2.
                double q = 1.0 / s.SubsamplingDenominator;
                per = (q * q) * alpha / (s.Sigma * s.Sigma);
            }
            total += per;
        }

        double eps = total + Math.Log(1.0 / delta) / (alpha - 1.0);
        return new RdpReport(alpha, total, eps, delta,
            $"{Ns}: steps={steps.Count}, alpha={alpha:R}, RDP={total:R}, eps@delta={eps:R}.");
    }
}
