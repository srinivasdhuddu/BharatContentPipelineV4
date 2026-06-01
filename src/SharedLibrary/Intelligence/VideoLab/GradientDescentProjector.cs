using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record GradientDescentReport(
    IReadOnlyList<double> Weights,
    int Iterations,
    int Dimension,
    double FinalGradientNorm,
    double StepSize,
    string Reason);

/// <summary>
/// Vanilla (batch) gradient descent for convex L-smooth objectives.
/// Update: x_{t+1} = x_t - (1/L) grad f(x_t).
/// For convex L-smooth f, f(x_T) - f* &lt;= L ||x_0 - x*||^2 / (2 T) -- O(1/T) rate.
/// </summary>
public static class GradientDescentProjector
{
    private const string Ns = "VL.cog.gd";

    public static GradientDescentReport Run(
        int dimension,
        double[] initial,
        Func<double[], double[]> gradient,
        double lipschitz,
        int iterations)
    {
        if (dimension <= 0) throw new ArgumentOutOfRangeException(nameof(dimension));
        if (initial is null) throw new ArgumentNullException(nameof(initial));
        if (initial.Length != dimension) throw new ArgumentException("initial length != dimension", nameof(initial));
        if (gradient is null) throw new ArgumentNullException(nameof(gradient));
        if (lipschitz <= 0) throw new ArgumentOutOfRangeException(nameof(lipschitz));
        if (iterations < 0) throw new ArgumentOutOfRangeException(nameof(iterations));

        double step = 1.0 / lipschitz;
        var x = (double[])initial.Clone();
        double gnorm = 0;

        for (int t = 0; t < iterations; t++)
        {
            var g = gradient(x);
            if (g is null || g.Length != dimension)
                throw new ArgumentException("gradient oracle returned wrong-shape vector", nameof(gradient));
            gnorm = 0;
            for (int i = 0; i < dimension; i++)
            {
                x[i] -= step * g[i];
                gnorm += g[i] * g[i];
            }
            gnorm = Math.Sqrt(gnorm);
        }

        return new GradientDescentReport(
            x, iterations, dimension, gnorm, step,
            $"{Ns}: dim={dimension}, T={iterations}, L={lipschitz}, step=1/L; rate O(1/T) on convex L-smooth.");
    }
}
