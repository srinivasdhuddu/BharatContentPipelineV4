using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record ProximalGradientReport(
    IReadOnlyList<double> Weights,
    int Iterations,
    int Dimension,
    int NonZeroCount,
    double StepSize,
    string Reason);

/// <summary>
/// Proximal gradient descent (ISTA) for composite F(x) = f(x) + lambda1 * ||x||_1
/// with f convex and L-smooth.
/// Update: x_{t+1} = soft_threshold( x_t - (1/L) grad f(x_t),  lambda1 / L ).
/// Soft-threshold: prox_{tau ||.||_1}(z)_i = sign(z_i) max(|z_i| - tau, 0).
/// Convergence: F(x_T) - F* &lt;= L ||x_0 - x*||^2 / (2 T) -- O(1/T) rate.
/// </summary>
public static class ProximalGradientProjector
{
    private const string Ns = "VL.cog.ista";

    public static ProximalGradientReport Run(
        int dimension,
        double[] initial,
        Func<double[], double[]> smoothGradient,
        double lipschitz,
        double l1,
        int iterations)
    {
        if (dimension <= 0) throw new ArgumentOutOfRangeException(nameof(dimension));
        if (initial is null) throw new ArgumentNullException(nameof(initial));
        if (initial.Length != dimension) throw new ArgumentException("initial length != dimension", nameof(initial));
        if (smoothGradient is null) throw new ArgumentNullException(nameof(smoothGradient));
        if (lipschitz <= 0) throw new ArgumentOutOfRangeException(nameof(lipschitz));
        if (l1 < 0) throw new ArgumentOutOfRangeException(nameof(l1));
        if (iterations < 0) throw new ArgumentOutOfRangeException(nameof(iterations));

        double step = 1.0 / lipschitz;
        double tau = l1 * step;
        var x = (double[])initial.Clone();

        for (int t = 0; t < iterations; t++)
        {
            var g = smoothGradient(x);
            if (g is null || g.Length != dimension)
                throw new ArgumentException("gradient oracle returned wrong-shape vector", nameof(smoothGradient));
            for (int i = 0; i < dimension; i++)
            {
                double z = x[i] - step * g[i];
                // soft-threshold
                if (z > tau) x[i] = z - tau;
                else if (z < -tau) x[i] = z + tau;
                else x[i] = 0.0;
            }
        }

        int nnz = 0;
        for (int i = 0; i < dimension; i++) if (x[i] != 0.0) nnz++;

        return new ProximalGradientReport(
            x, iterations, dimension, nnz, step,
            $"{Ns}: dim={dimension}, T={iterations}, L={lipschitz}, l1={l1}; ISTA, rate O(1/T) on convex L-smooth + l1.");
    }
}
