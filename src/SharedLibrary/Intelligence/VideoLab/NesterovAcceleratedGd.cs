using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record NesterovReport(
    IReadOnlyList<double> Weights,
    int Iterations,
    int Dimension,
    double FinalGradientNorm,
    double StepSize,
    string Reason);

/// <summary>
/// Nesterov's accelerated gradient method (constant-step variant) for convex L-smooth f.
/// y_t = x_t + ((t-1)/(t+2)) (x_t - x_{t-1});  x_{t+1} = y_t - (1/L) grad f(y_t).
/// Convergence: f(x_T) - f* &lt;= 2 L ||x_0 - x*||^2 / (T+1)^2 -- O(1/T^2) rate.
/// </summary>
public static class NesterovAcceleratedGd
{
    private const string Ns = "VL.cog.nag";

    public static NesterovReport Run(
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
        var xPrev = (double[])initial.Clone();
        var y = new double[dimension];
        double gnorm = 0;

        for (int t = 0; t < iterations; t++)
        {
            double mom = (double)(t - 1) / (t + 2);
            if (t == 0) mom = 0; // first step is plain GD
            for (int i = 0; i < dimension; i++) y[i] = x[i] + mom * (x[i] - xPrev[i]);
            var g = gradient(y);
            if (g is null || g.Length != dimension)
                throw new ArgumentException("gradient oracle returned wrong-shape vector", nameof(gradient));
            gnorm = 0;
            var xNext = new double[dimension];
            for (int i = 0; i < dimension; i++)
            {
                xNext[i] = y[i] - step * g[i];
                gnorm += g[i] * g[i];
            }
            gnorm = Math.Sqrt(gnorm);
            xPrev = x;
            x = xNext;
        }

        return new NesterovReport(
            x, iterations, dimension, gnorm, step,
            $"{Ns}: dim={dimension}, T={iterations}, L={lipschitz}; rate O(1/T^2) on convex L-smooth (Nesterov 1983).");
    }
}
