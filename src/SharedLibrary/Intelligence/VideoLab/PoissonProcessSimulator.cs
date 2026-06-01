using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record PoissonProcessSample(
    double[] EventTimes,
    int Count,
    string Reason);

/// <summary>
/// Homogeneous Poisson process simulator on [0, T] with rate lambda &gt; 0.
/// Uses the standard inter-arrival sampling: T_{k+1} - T_k ~ Exp(lambda),
/// sampled by inverse CDF (-log U / lambda). Counts in any sub-interval
/// are Poisson(lambda * length). Seeded RNG for determinism.
/// </summary>
public static class PoissonProcessSimulator
{
    private const string Ns = "VL.cog.poisson";

    public static PoissonProcessSample Sample(double lambda, double T, int seed = 0)
    {
        if (!(lambda > 0)) throw new ArgumentOutOfRangeException(nameof(lambda));
        if (!(T >= 0)) throw new ArgumentOutOfRangeException(nameof(T));
        var rng = new Random(seed);
        var times = new List<double>();
        double t = 0;
        while (true)
        {
            double u = rng.NextDouble();
            if (u <= 0) u = 1e-300;
            double dt = -Math.Log(u) / lambda;
            t += dt;
            if (t > T) break;
            times.Add(t);
        }
        return new PoissonProcessSample(times.ToArray(), times.Count, $"{Ns} lambda={lambda:G6}, T={T:G6}, count={times.Count}");
    }
}
