using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record NormalisedCutResult(
    IReadOnlyList<bool> Side,
    double Ncut,
    double Cut,
    double VolA,
    double VolB,
    string Reason);

/// <summary>
/// Shi-Malik normalised cut. Uses the Fiedler vector of the symmetric
/// normalised Laplacian L_sym = I - D^{-1/2} W D^{-1/2} (computed via the
/// generalised eigenproblem L v = lambda D v ⇔ Fiedler of L). Then sweeps
/// the threshold over the sorted Fiedler entries, picking the split that
/// minimises Ncut(A,B) = cut(A,B)/vol(A) + cut(A,B)/vol(B). This is the
/// optimal sweep cut, the discrete relaxation of the continuous Ncut SDP.
/// </summary>
public static class NormalisedCutPartitioner
{
    private const string Ns = "VL.cog.ncut";

    public static NormalisedCutResult Solve(double[,] weights)
    {
        if (weights is null) throw new ArgumentNullException(nameof(weights));
        int n = weights.GetLength(0);
        if (weights.GetLength(1) != n) throw new ArgumentException("weights must be square.", nameof(weights));
        if (n < 2) throw new ArgumentException("at least 2 nodes required.", nameof(weights));
        for (int i = 0; i < n; i++)
            for (int j = 0; j < n; j++)
                if (weights[i, j] < 0) throw new ArgumentOutOfRangeException(nameof(weights), "weights must be non-negative.");

        var fiedler = FiedlerSpectralBisection.Solve(weights);
        var v = new double[n];
        for (int i = 0; i < n; i++) v[i] = fiedler.FiedlerVector[i];

        // Sort vertices by Fiedler value.
        var idx = new int[n];
        for (int i = 0; i < n; i++) idx[i] = i;
        Array.Sort(idx, (a, b) => v[a].CompareTo(v[b]));

        // Degrees.
        var deg = new double[n];
        double totalVol = 0;
        for (int i = 0; i < n; i++)
        {
            double s = 0;
            for (int j = 0; j < n; j++) if (i != j) s += weights[i, j];
            deg[i] = s; totalVol += s;
        }

        // Sweep cut: try every threshold (split into k smallest vs rest).
        double bestNcut = double.PositiveInfinity;
        int bestK = 1;
        double bestCut = 0, bestVolA = 0, bestVolB = totalVol;

        var inA = new bool[n];
        for (int k = 1; k < n; k++)
        {
            inA[idx[k - 1]] = true;
            // Compute cut and volA from scratch (n^2 sweep, n iterations -> O(n^3) total; ok for unit test sizes).
            double cut = 0, volA = 0;
            for (int i = 0; i < n; i++)
            {
                if (inA[i]) volA += deg[i];
                for (int j = i + 1; j < n; j++)
                    if (inA[i] != inA[j]) cut += weights[i, j];
            }
            double volB = totalVol - volA;
            if (volA <= 0 || volB <= 0) continue;
            double ncut = cut / volA + cut / volB;
            if (ncut < bestNcut)
            {
                bestNcut = ncut; bestK = k; bestCut = cut; bestVolA = volA; bestVolB = volB;
            }
        }

        var side = new bool[n];
        for (int k = 0; k < bestK; k++) side[idx[k]] = true;

        return new NormalisedCutResult(side, bestNcut, bestCut, bestVolA, bestVolB,
            $"{Ns} n={n}, ncut={bestNcut:G6}, cut={bestCut:G6}");
    }
}
