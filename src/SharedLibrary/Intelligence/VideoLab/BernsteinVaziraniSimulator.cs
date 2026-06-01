using System;
using System.Numerics;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record BernsteinVaziraniResult(
    int RecoveredHidden,
    bool Match,
    string Reason);

/// <summary>
/// Bernstein-Vazirani simulator. For f(x) = s . x mod 2 with hidden
/// n-bit string s, a single oracle query returns s exactly. Using
/// phase kickback the post-oracle state on the data register is
///     1/sqrt(N) sum_x (-1)^(s.x) |x&gt;
/// and the final Hadamard layer yields |s&gt; deterministically.
/// </summary>
public static class BernsteinVaziraniSimulator
{
    private const string Ns = "VL.cog.qbv";

    public static BernsteinVaziraniResult Run(int nQubits, int hiddenString)
    {
        if (nQubits <= 0 || nQubits > 14) throw new ArgumentOutOfRangeException(nameof(nQubits));
        int dim = 1 << nQubits;
        if (hiddenString < 0 || hiddenString >= dim) throw new ArgumentOutOfRangeException(nameof(hiddenString));

        double inv = 1.0 / Math.Sqrt(dim);
        var state = new Complex[dim];
        for (int x = 0; x < dim; x++)
        {
            int dot = System.Numerics.BitOperations.PopCount((uint)(hiddenString & x)) & 1;
            state[x] = (dot == 0 ? inv : -inv);
        }
        for (int q = 0; q < nQubits; q++) QuantumStateVectorSim.ApplyH(state, q, nQubits);

        // Find argmax probability index.
        int best = 0;
        double bestP = 0;
        for (int i = 0; i < dim; i++)
        {
            double p = state[i].Magnitude * state[i].Magnitude;
            if (p > bestP) { bestP = p; best = i; }
        }
        bool ok = best == hiddenString && bestP > 0.99;
        return new BernsteinVaziraniResult(best, ok, $"{Ns} n={nQubits}, s={hiddenString}, recovered={best}");
    }
}
