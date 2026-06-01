using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record OgdReport(
    IReadOnlyList<double> Weights,
    int Rounds,
    int Dimension,
    double FinalLearningRate,
    string Reason);

/// <summary>
/// Online (projected) gradient descent (Zinkevich 2003) on the L2-ball of radius R.
/// Update: w_{t+1} = Pi_R( w_t - eta_t g_t )  with eta_t = R / (G * sqrt(t+1)).
/// Static-regret bound: sum_t f_t(w_t) - min_{w in K} sum_t f_t(w) &lt;= R G sqrt(T)
/// for convex losses with sub-gradients of norm &lt;= G and feasible set K = {w : ||w||_2 &lt;= R}.
/// </summary>
public static class OnlineGradientDescent
{
    private const string Ns = "VL.cog.ogd";

    public static OgdReport Run(
        int dimension,
        IReadOnlyList<double[]> gradients,
        double radius,
        double gradientBound)
    {
        if (dimension <= 0) throw new ArgumentOutOfRangeException(nameof(dimension));
        if (gradients is null) throw new ArgumentNullException(nameof(gradients));
        if (radius <= 0) throw new ArgumentOutOfRangeException(nameof(radius));
        if (gradientBound <= 0) throw new ArgumentOutOfRangeException(nameof(gradientBound));
        for (int t = 0; t < gradients.Count; t++)
            if (gradients[t] is null || gradients[t].Length != dimension)
                throw new ArgumentException($"gradient[{t}] length != dimension", nameof(gradients));

        var w = new double[dimension];
        double eta = 0;

        for (int t = 0; t < gradients.Count; t++)
        {
            eta = radius / (gradientBound * Math.Sqrt(t + 1));
            var g = gradients[t];
            for (int i = 0; i < dimension; i++) w[i] -= eta * g[i];
            // Project onto ||w|| <= radius.
            double norm2 = 0;
            for (int i = 0; i < dimension; i++) norm2 += w[i] * w[i];
            if (norm2 > radius * radius)
            {
                double scale = radius / Math.Sqrt(norm2);
                for (int i = 0; i < dimension; i++) w[i] *= scale;
            }
        }

        return new OgdReport(
            w,
            gradients.Count,
            dimension,
            eta,
            $"{Ns}: dim={dimension}, T={gradients.Count}, R={radius}, G={gradientBound}; regret <= R G sqrt(T).");
    }
}
