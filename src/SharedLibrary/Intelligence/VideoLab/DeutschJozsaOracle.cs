using System;
using System.Numerics;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record DeutschJozsaResult(
    bool IsConstant,
    double ZeroStringProbability,
    string Reason);

/// <summary>
/// Deutsch-Jozsa algorithm simulator. Given a function
/// f : {0,1}^n -&gt; {0,1} promised to be either constant or balanced,
/// the algorithm decides which with a single oracle query. We use the
/// phase-kickback formulation: starting from |+&gt;^n, apply the oracle
/// |x&gt; -&gt; (-1)^f(x) |x&gt;, then a final layer of Hadamards. The
/// probability of measuring the all-zero string is exactly 1 if
/// constant, exactly 0 if balanced.
/// </summary>
public static class DeutschJozsaOracle
{
    private const string Ns = "VL.cog.qdj";

    public static DeutschJozsaResult Run(int[] f, int nQubits)
    {
        if (f is null) throw new ArgumentNullException(nameof(f));
        if (nQubits <= 0 || nQubits > 14) throw new ArgumentOutOfRangeException(nameof(nQubits));
        int dim = 1 << nQubits;
        if (f.Length != dim) throw new ArgumentException("f must have 2^n entries.", nameof(f));
        for (int i = 0; i < dim; i++) if (f[i] != 0 && f[i] != 1) throw new ArgumentOutOfRangeException(nameof(f));

        // Equal superposition with phase kickback: amplitudes are (-1)^f(x) / sqrt(2^n).
        double inv = 1.0 / Math.Sqrt(dim);
        var state = new Complex[dim];
        for (int x = 0; x < dim; x++) state[x] = (f[x] == 0 ? inv : -inv);

        // Final Hadamards on all qubits.
        for (int q = 0; q < nQubits; q++) QuantumStateVectorSim.ApplyH(state, q, nQubits);

        double p0 = state[0].Magnitude * state[0].Magnitude;
        bool constant = p0 > 0.5;
        return new DeutschJozsaResult(constant, p0, $"{Ns} n={nQubits}, P(0...0)={p0:F4}");
    }
}
