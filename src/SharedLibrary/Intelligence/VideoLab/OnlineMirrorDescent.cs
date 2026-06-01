using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record OmdResult(
    IReadOnlyList<double[]> Iterates,
    IReadOnlyList<double> Losses,
    double TotalLoss,
    string Reason);

/// <summary>
/// Online Mirror Descent on the probability simplex with negative-entropy
/// mirror map (equivalent to entropic FTRL → exponentiated gradient).
/// Update: x_{t+1,i} ∝ x_{t,i} * exp(-eta * g_{t,i}). Regret bound on the
/// simplex: R_T &lt;= (log K)/eta + eta * G^2 T / 2 where G = max gradient
/// L_inf norm.
/// </summary>
public static class OnlineMirrorDescent
{
    private const string Ns = "VL.cog.omd";

    public static OmdResult Play(double[][] gradients, double eta)
    {
        if (gradients is null) throw new ArgumentNullException(nameof(gradients));
        if (gradients.Length == 0) throw new ArgumentException("gradients must be non-empty.", nameof(gradients));
        if (!(eta > 0)) throw new ArgumentOutOfRangeException(nameof(eta), "eta must be positive.");
        int K = gradients[0].Length;
        if (K == 0) throw new ArgumentException("dim must be positive.", nameof(gradients));
        for (int t = 0; t < gradients.Length; t++)
        {
            if (gradients[t] is null) throw new ArgumentException("gradient row null.", nameof(gradients));
            if (gradients[t].Length != K) throw new ArgumentException("gradient row width mismatch.", nameof(gradients));
        }

        int T = gradients.Length;
        var x = new double[K];
        for (int i = 0; i < K; i++) x[i] = 1.0 / K;
        var iters = new double[T + 1][];
        iters[0] = (double[])x.Clone();
        var losses = new double[T];
        double total = 0;

        for (int t = 0; t < T; t++)
        {
            // loss = <g_t, x_t>
            double l = 0;
            for (int i = 0; i < K; i++) l += gradients[t][i] * x[i];
            losses[t] = l; total += l;

            // multiplicative update + simplex projection (renormalisation).
            double maxNeg = double.NegativeInfinity;
            var logx = new double[K];
            for (int i = 0; i < K; i++)
            {
                logx[i] = (x[i] > 0 ? Math.Log(x[i]) : -1e300) - eta * gradients[t][i];
                if (logx[i] > maxNeg) maxNeg = logx[i];
            }
            double Z = 0;
            for (int i = 0; i < K; i++) { x[i] = Math.Exp(logx[i] - maxNeg); Z += x[i]; }
            for (int i = 0; i < K; i++) x[i] /= Z;
            iters[t + 1] = (double[])x.Clone();
        }

        return new OmdResult(iters, losses, total, $"{Ns} T={T}, K={K}, eta={eta:G6}, total={total:G6}");
    }
}
