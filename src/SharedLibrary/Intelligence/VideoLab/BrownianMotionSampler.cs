using System;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record BrownianPath(
    double[] Times,
    double[] Values,
    string Reason);

/// <summary>
/// Standard Brownian motion (Wiener process) sampler on [0, T] with N
/// equispaced time steps. W_0 = 0 and W_{k+1} - W_k ~ N(0, dt). Gaussian
/// increments are produced via the Box-Muller transform from a seeded
/// uniform RNG. Quadratic variation [W,W]_T = T almost surely.
/// </summary>
public static class BrownianMotionSampler
{
    private const string Ns = "VL.cog.bm";

    public static BrownianPath Sample(double T, int steps, int seed = 0)
    {
        if (!(T > 0)) throw new ArgumentOutOfRangeException(nameof(T));
        if (steps <= 0) throw new ArgumentOutOfRangeException(nameof(steps));
        var rng = new Random(seed);
        double dt = T / steps;
        double sigma = Math.Sqrt(dt);
        var times = new double[steps + 1];
        var w = new double[steps + 1];
        for (int k = 0; k < steps; k++)
        {
            double u1 = Math.Max(rng.NextDouble(), 1e-300);
            double u2 = rng.NextDouble();
            double z = Math.Sqrt(-2 * Math.Log(u1)) * Math.Cos(2 * Math.PI * u2);
            w[k + 1] = w[k] + sigma * z;
            times[k + 1] = (k + 1) * dt;
        }
        return new BrownianPath(times, w, $"{Ns} T={T:G6}, steps={steps}, dt={dt:G6}");
    }
}
