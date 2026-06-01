using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record FrankWolfeResult(
    double[] X,
    double Objective,
    int Iters,
    string Reason);

/// <summary>
/// Frank-Wolfe (Conditional Gradient) on the unit probability simplex.
/// At each iter: s = e_{argmin g}; x &lt;- (1 - gamma) x + gamma s with
/// gamma = 2/(t+2). Convergence rate O(1/t) on smooth convex objectives;
/// projection-free (only requires linear minimisation oracle, here trivially
/// argmin over simplex = unit vector at coordinate of smallest gradient).
/// </summary>
public static class FrankWolfeConditionalGradient
{
    private const string Ns = "VL.cog.fw";

    public static FrankWolfeResult Solve(
        Func<double[], double> obj,
        Func<double[], double[]> grad,
        int dim,
        int maxIter = 500,
        double tol = 1e-9)
    {
        if (obj is null) throw new ArgumentNullException(nameof(obj));
        if (grad is null) throw new ArgumentNullException(nameof(grad));
        if (dim <= 0) throw new ArgumentOutOfRangeException(nameof(dim));
        if (maxIter <= 0) throw new ArgumentOutOfRangeException(nameof(maxIter));
        if (!(tol > 0)) throw new ArgumentOutOfRangeException(nameof(tol));

        var x = new double[dim];
        for (int i = 0; i < dim; i++) x[i] = 1.0 / dim;

        int it = 0;
        for (it = 0; it < maxIter; it++)
        {
            var g = grad(x);
            if (g is null || g.Length != dim) throw new InvalidOperationException("grad returned bad result.");

            // Linear minimisation oracle: argmin_{s in simplex} <g, s> = e_{j*} where j* = argmin g.
            int jStar = 0; double best = g[0];
            for (int i = 1; i < dim; i++) if (g[i] < best) { best = g[i]; jStar = i; }

            // FW gap: <g, x - s> = <g, x> - g[jStar].
            double gx = 0; for (int i = 0; i < dim; i++) gx += g[i] * x[i];
            double gap = gx - g[jStar];
            if (gap < tol) { it++; break; }

            double gamma = 2.0 / (it + 2);
            for (int i = 0; i < dim; i++) x[i] = (1 - gamma) * x[i] + (i == jStar ? gamma : 0);
        }

        return new FrankWolfeResult(x, obj(x), it, $"{Ns} dim={dim}, iters={it}, obj={obj(x):G6}");
    }
}
