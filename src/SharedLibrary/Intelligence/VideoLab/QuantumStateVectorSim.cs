using System;
using System.Numerics;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record QuantumStateResult(
    Complex[] Amplitudes,
    double[] Probabilities,
    string Reason);

/// <summary>
/// Minimal state-vector simulator for n qubits. State has 2^n complex
/// amplitudes indexed by computational basis. Supports H (Hadamard) and
/// X (Pauli-X) single-qubit gates, applied via the standard tensor
/// expansion: for each pair of basis states differing only in qubit q,
/// mix their amplitudes with the 2x2 gate matrix.
/// </summary>
public static class QuantumStateVectorSim
{
    private const string Ns = "VL.cog.qsim";
    private static readonly double InvSqrt2 = 1.0 / Math.Sqrt(2.0);

    public static Complex[] Zero(int nQubits)
    {
        if (nQubits <= 0 || nQubits > 16) throw new ArgumentOutOfRangeException(nameof(nQubits));
        var amps = new Complex[1 << nQubits];
        amps[0] = Complex.One;
        return amps;
    }

    public static void ApplyH(Complex[] state, int qubit, int nQubits)
    {
        int dim = 1 << nQubits;
        int mask = 1 << qubit;
        for (int i = 0; i < dim; i++)
        {
            if ((i & mask) != 0) continue;
            int j = i | mask;
            var a = state[i];
            var b = state[j];
            state[i] = (a + b) * InvSqrt2;
            state[j] = (a - b) * InvSqrt2;
        }
    }

    public static void ApplyX(Complex[] state, int qubit, int nQubits)
    {
        int dim = 1 << nQubits;
        int mask = 1 << qubit;
        for (int i = 0; i < dim; i++)
        {
            if ((i & mask) != 0) continue;
            int j = i | mask;
            (state[i], state[j]) = (state[j], state[i]);
        }
    }

    public static QuantumStateResult Probabilities(Complex[] state)
    {
        var p = new double[state.Length];
        for (int i = 0; i < state.Length; i++) p[i] = state[i].Magnitude * state[i].Magnitude;
        return new QuantumStateResult(state, p, $"{Ns} dim={state.Length}");
    }
}
