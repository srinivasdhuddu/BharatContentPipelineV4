using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record GibbsSamplerReport(
    IReadOnlyList<int> FinalAssignment,
    IReadOnlyList<double[]> EmpiricalMarginals,
    int Iterations,
    int BurnIn,
    string Reason);

/// <summary>
/// Gibbs sampler for a discrete pairwise Markov random field.
/// At each step variable i is resampled from p(x_i | x_{-i}) ∝ phi_i(x_i) ∏_{j ∈ N(i)} psi_{ij}(x_i, x_j).
/// Deterministic-seed Lehmer LCG so output is reproducible. Empirical marginals are the
/// time-average over samples after burn-in (ergodic theorem: → π(x_i) as T→∞ when chain
/// is irreducible and aperiodic).
/// </summary>
public static class GibbsSampler
{
    private const string Ns = "VL.cog.gibbs";

    public sealed record Edge(int I, int J, double[,] Psi);

    public static GibbsSamplerReport Run(
        int nodeCount,
        int domainSize,
        IReadOnlyList<double[]> unary,
        IReadOnlyList<Edge> edges,
        int iterations,
        int burnIn,
        ulong seed)
    {
        if (nodeCount <= 0) throw new ArgumentOutOfRangeException(nameof(nodeCount));
        if (domainSize <= 0) throw new ArgumentOutOfRangeException(nameof(domainSize));
        if (iterations <= 0) throw new ArgumentOutOfRangeException(nameof(iterations));
        if (burnIn < 0 || burnIn >= iterations) throw new ArgumentOutOfRangeException(nameof(burnIn));
        if (unary is null) throw new ArgumentNullException(nameof(unary));
        if (edges is null) throw new ArgumentNullException(nameof(edges));
        if (unary.Count != nodeCount) throw new ArgumentException("unary count != nodeCount", nameof(unary));
        foreach (var phi in unary)
        {
            if (phi is null || phi.Length != domainSize) throw new ArgumentException("unary[i] length != domainSize", nameof(unary));
            for (int k = 0; k < domainSize; k++) if (phi[k] < 0) throw new ArgumentOutOfRangeException(nameof(unary), "unary must be non-negative");
        }

        var nbr = new List<(int Other, int EdgeIdx, bool Forward)>[nodeCount];
        for (int i = 0; i < nodeCount; i++) nbr[i] = new();
        for (int e = 0; e < edges.Count; e++)
        {
            var ed = edges[e];
            if (ed is null) throw new ArgumentException("null edge", nameof(edges));
            if (ed.I < 0 || ed.I >= nodeCount || ed.J < 0 || ed.J >= nodeCount) throw new ArgumentOutOfRangeException(nameof(edges));
            if (ed.I == ed.J) throw new ArgumentException("self-loop", nameof(edges));
            if (ed.Psi.GetLength(0) != domainSize || ed.Psi.GetLength(1) != domainSize) throw new ArgumentException("psi shape mismatch", nameof(edges));
            for (int a = 0; a < domainSize; a++)
                for (int b = 0; b < domainSize; b++)
                    if (ed.Psi[a, b] < 0) throw new ArgumentOutOfRangeException(nameof(edges), "psi must be non-negative");
            nbr[ed.I].Add((ed.J, e, true));
            nbr[ed.J].Add((ed.I, e, false));
        }

        // Initial assignment: argmax of unary (deterministic, ties broken by lower index).
        var x = new int[nodeCount];
        for (int i = 0; i < nodeCount; i++)
        {
            int best = 0;
            for (int k = 1; k < domainSize; k++) if (unary[i][k] > unary[i][best]) best = k;
            x[i] = best;
        }

        var counts = new long[nodeCount, domainSize];
        ulong state = seed == 0 ? 0x9E3779B97F4A7C15UL : seed;

        var p = new double[domainSize];
        for (int t = 0; t < iterations; t++)
        {
            for (int i = 0; i < nodeCount; i++)
            {
                double total = 0;
                for (int k = 0; k < domainSize; k++)
                {
                    double prob = unary[i][k];
                    foreach (var (other, eIdx, fwd) in nbr[i])
                    {
                        var psi = edges[eIdx].Psi;
                        prob *= fwd ? psi[k, x[other]] : psi[x[other], k];
                    }
                    p[k] = prob;
                    total += prob;
                }
                if (total <= 0) throw new InvalidOperationException("conditional has zero mass; check potentials.");
                double u = NextDouble(ref state) * total;
                double acc = 0;
                int chosen = domainSize - 1;
                for (int k = 0; k < domainSize; k++) { acc += p[k]; if (u <= acc) { chosen = k; break; } }
                x[i] = chosen;
            }
            if (t >= burnIn)
                for (int i = 0; i < nodeCount; i++) counts[i, x[i]]++;
        }

        long kept = iterations - burnIn;
        var marg = new double[nodeCount][];
        for (int i = 0; i < nodeCount; i++)
        {
            marg[i] = new double[domainSize];
            for (int k = 0; k < domainSize; k++) marg[i][k] = (double)counts[i, k] / kept;
        }

        return new GibbsSamplerReport(
            (int[])x.Clone(),
            marg,
            iterations,
            burnIn,
            $"{Ns}: T={iterations}, burn={burnIn}, seed={seed}; ergodic average → stationary marginals.");
    }

    private static double NextDouble(ref ulong state)
    {
        // SplitMix64 style.
        state += 0x9E3779B97F4A7C15UL;
        ulong z = state;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        z = z ^ (z >> 31);
        // Map to [0,1).
        return (z >> 11) * (1.0 / (1UL << 53));
    }
}
