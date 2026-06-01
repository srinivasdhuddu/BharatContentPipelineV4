using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record FtrlReport(
    IReadOnlyList<double> Weights,
    int Rounds,
    int Dimension,
    string Reason);

/// <summary>
/// FTRL-Proximal with L1 + L2 regularisation (McMahan 2013) for online linear regression /
/// logistic-like updates. Maintains z and n per coordinate; closed-form weight at each step:
///   w_i = 0                                     if |z_i| &lt;= lambda1
///   w_i = -(z_i - sign(z_i)*lambda1) / ((beta + sqrt(n_i))/alpha + lambda2)  otherwise
/// After processing T (gradient, learning-rate-scaling) updates the function returns the
/// final implicit weight vector. We accept gradients g_t directly (caller computes them).
/// </summary>
public static class FtrlProximalOptimizer
{
    private const string Ns = "VL.cog.ftrl";

    public static FtrlReport Run(
        int dimension,
        IReadOnlyList<double[]> gradients,
        double alpha = 0.1,
        double beta = 1.0,
        double lambda1 = 0.0,
        double lambda2 = 0.0)
    {
        if (dimension <= 0) throw new ArgumentOutOfRangeException(nameof(dimension));
        if (gradients is null) throw new ArgumentNullException(nameof(gradients));
        if (alpha <= 0) throw new ArgumentOutOfRangeException(nameof(alpha));
        if (beta < 0) throw new ArgumentOutOfRangeException(nameof(beta));
        if (lambda1 < 0) throw new ArgumentOutOfRangeException(nameof(lambda1));
        if (lambda2 < 0) throw new ArgumentOutOfRangeException(nameof(lambda2));
        for (int t = 0; t < gradients.Count; t++)
            if (gradients[t] is null || gradients[t].Length != dimension)
                throw new ArgumentException($"gradient[{t}] length != dimension", nameof(gradients));

        var z = new double[dimension];
        var n = new double[dimension];
        var w = new double[dimension];

        for (int t = 0; t < gradients.Count; t++)
        {
            var g = gradients[t];
            // Compute weights based on current z, n.
            for (int i = 0; i < dimension; i++)
            {
                if (Math.Abs(z[i]) <= lambda1)
                {
                    w[i] = 0;
                }
                else
                {
                    double sign = z[i] >= 0 ? 1.0 : -1.0;
                    w[i] = -(z[i] - sign * lambda1) / ((beta + Math.Sqrt(n[i])) / alpha + lambda2);
                }
            }
            // Apply update.
            for (int i = 0; i < dimension; i++)
            {
                double sigma = (Math.Sqrt(n[i] + g[i] * g[i]) - Math.Sqrt(n[i])) / alpha;
                z[i] += g[i] - sigma * w[i];
                n[i] += g[i] * g[i];
            }
        }

        // Final weight read-out.
        var finalW = new double[dimension];
        for (int i = 0; i < dimension; i++)
        {
            if (Math.Abs(z[i]) <= lambda1) finalW[i] = 0;
            else
            {
                double sign = z[i] >= 0 ? 1.0 : -1.0;
                finalW[i] = -(z[i] - sign * lambda1) / ((beta + Math.Sqrt(n[i])) / alpha + lambda2);
            }
        }

        return new FtrlReport(
            finalW,
            gradients.Count,
            dimension,
            $"{Ns}: alpha={alpha}, beta={beta}, l1={lambda1}, l2={lambda2}, T={gradients.Count}; closed-form prox-step.");
    }
}
