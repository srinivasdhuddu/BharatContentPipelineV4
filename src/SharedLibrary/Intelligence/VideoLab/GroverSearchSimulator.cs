using System;
using System.Numerics;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record GroverResult(
    int Iterations,
    double MarkedProbability,
    string Reason);

/// <summary>
/// Grover search amplitude amplification. For an N=2^n element search
/// space with a single marked item, the optimal iteration count is
/// k* = floor(pi/4 * sqrt(N)). Each iteration applies the oracle
/// (sign flip on marked) followed by the diffusion operator
/// 2|s&gt;&lt;s| - I, where |s&gt; is the uniform superposition.
/// </summary>
public static class GroverSearchSimulator
{
    private const string Ns = "VL.cog.qgrover";

    public static GroverResult Run(int nQubits, int markedIndex, int? iterations = null)
    {
        if (nQubits <= 0 || nQubits > 14) throw new ArgumentOutOfRangeException(nameof(nQubits));
        int dim = 1 << nQubits;
        if (markedIndex < 0 || markedIndex >= dim) throw new ArgumentOutOfRangeException(nameof(markedIndex));
        int k = iterations ?? (int)Math.Floor(Math.PI / 4.0 * Math.Sqrt(dim));
        if (k < 0) throw new ArgumentOutOfRangeException(nameof(iterations));

        double inv = 1.0 / Math.Sqrt(dim);
        var state = new double[dim];
        for (int i = 0; i < dim; i++) state[i] = inv;

        for (int it = 0; it < k; it++)
        {
            // Oracle: flip sign on marked.
            state[markedIndex] = -state[markedIndex];
            // Diffusion: 2 mean - x.
            double mean = 0;
            for (int i = 0; i < dim; i++) mean += state[i];
            mean /= dim;
            for (int i = 0; i < dim; i++) state[i] = 2 * mean - state[i];
        }
        double p = state[markedIndex] * state[markedIndex];
        return new GroverResult(k, p, $"{Ns} n={nQubits}, k={k}, P(marked)={p:F4}");
    }
}
