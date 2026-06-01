using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record NesterovResult(
    double[] X,
    double Objective,
    int Iters,
    string Reason);

/// <summary>
/// Nesterov's Accelerated Gradient method (constant-step variant) for
/// minimising an L-smooth convex f. Sequence:
///   y_t = x_t + beta_t (x_t - x_{t-1})
///   x_{t+1} = y_t - (1/L) ∇f(y_t)
/// with the canonical momentum schedule beta_t = (t-1)/(t+2) (or
/// (lambda_{t-1} - 1)/lambda_t with lambda_t recurrence). Achieves
/// O(L/t^2) convergence in objective gap, the optimal first-order rate.
/// </summary>
public static class NesterovAcceleratedGradient
{
    private const string Ns = "VL.cog.nag";

    public static NesterovResult Minimise(
        Func<double[], double> obj,
        Func<double[], double[]> grad,
        double[] x0,
        double L,
        int maxIter = 1000,
        double tol = 1e-12)
    {
        if (obj is null) throw new ArgumentNullException(nameof(obj));
        if (grad is null) throw new ArgumentNullException(nameof(grad));
        if (x0 is null) throw new ArgumentNullException(nameof(x0));
        if (x0.Length == 0) throw new ArgumentException("x0 must be non-empty.", nameof(x0));
        if (!(L > 0)) throw new ArgumentOutOfRangeException(nameof(L));
        if (maxIter <= 0) throw new ArgumentOutOfRangeException(nameof(maxIter));
        if (!(tol > 0)) throw new ArgumentOutOfRangeException(nameof(tol));

        int n = x0.Length;
        var x = (double[])x0.Clone();
        var xPrev = (double[])x0.Clone();
        double lambdaPrev = 0;
        int it = 0;
        for (it = 0; it < maxIter; it++)
        {
            double lambda = (1 + Math.Sqrt(1 + 4 * lambdaPrev * lambdaPrev)) / 2.0;
            double gamma = (1 - lambdaPrev) / lambda;

            // y_t = x + ((t-1)/(t+2))-ish * (x - xPrev); using -gamma form for Nesterov:
            // momentum coefficient = (lambdaPrev - 1)/lambda for proximal-gradient form.
            double beta = (lambdaPrev - 1) / lambda;
            var y = new double[n];
            for (int i = 0; i < n; i++) y[i] = x[i] + beta * (x[i] - xPrev[i]);

            var g = grad(y);
            if (g is null || g.Length != n) throw new InvalidOperationException("grad returned bad result.");

            var xNew = new double[n];
            for (int i = 0; i < n; i++) xNew[i] = y[i] - g[i] / L;

            double diff = 0;
            for (int i = 0; i < n; i++) diff += (xNew[i] - x[i]) * (xNew[i] - x[i]);
            xPrev = x;
            x = xNew;
            lambdaPrev = lambda;
            if (Math.Sqrt(diff) < tol) { it++; break; }
        }

        return new NesterovResult(x, obj(x), it, $"{Ns} n={n}, L={L:G6}, iters={it}, obj={obj(x):G6}");
    }
}
