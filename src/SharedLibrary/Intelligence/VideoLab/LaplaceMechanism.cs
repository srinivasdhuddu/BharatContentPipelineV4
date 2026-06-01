using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record LaplaceReport(
    IReadOnlyList<double> NoisyValues,
    double Scale,
    double Epsilon,
    double Sensitivity,
    string Reason);

/// <summary>
/// Laplace mechanism for (epsilon, 0)-differential privacy.
/// For a query f with L1-sensitivity Delta, releasing f(x) + Lap(b) with b = Delta / eps
/// satisfies eps-DP. Pure projection: caller supplies a deterministic uniform[0,1)
/// noise stream; we invert the Laplace CDF using -b * sign(u) * ln(1 - 2|u|).
/// </summary>
public static class LaplaceMechanism
{
    private const string Ns = "VL.cog.laplace";

    public static LaplaceReport Privatize(
        IReadOnlyList<double> values,
        double sensitivity,
        double epsilon,
        IReadOnlyList<double> uniformSamples)
    {
        if (values is null) throw new ArgumentNullException(nameof(values));
        if (uniformSamples is null) throw new ArgumentNullException(nameof(uniformSamples));
        if (values.Count == 0) throw new ArgumentException("values must be non-empty.", nameof(values));
        if (!double.IsFinite(sensitivity) || sensitivity <= 0)
            throw new ArgumentOutOfRangeException(nameof(sensitivity), "sensitivity must be > 0.");
        if (!double.IsFinite(epsilon) || epsilon <= 0)
            throw new ArgumentOutOfRangeException(nameof(epsilon), "epsilon must be > 0.");
        if (uniformSamples.Count != values.Count)
            throw new ArgumentException("uniformSamples count must match values count.", nameof(uniformSamples));

        double scale = sensitivity / epsilon;
        var noisy = new double[values.Count];
        for (int i = 0; i < values.Count; i++)
        {
            double u = uniformSamples[i];
            if (!double.IsFinite(u) || u <= 0 || u >= 1)
                throw new ArgumentOutOfRangeException(nameof(uniformSamples),
                    "Each sample must lie strictly in (0,1).");

            // Laplace inverse CDF on (0,1): centered at 0, scale b.
            double centered = u - 0.5;
            double sign = centered >= 0 ? 1.0 : -1.0;
            double noise = -scale * sign * Math.Log(1.0 - 2.0 * Math.Abs(centered));
            noisy[i] = values[i] + noise;
        }

        return new LaplaceReport(noisy, scale, epsilon, sensitivity,
            $"{Ns}: |x|={values.Count}, b=Delta/eps={scale:R}.");
    }
}
