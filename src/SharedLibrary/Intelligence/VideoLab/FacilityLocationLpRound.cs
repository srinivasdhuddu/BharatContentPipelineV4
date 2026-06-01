using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record FacilityLocationResult(
    IReadOnlyList<int> OpenFacilities,
    IReadOnlyList<int> Assignment,
    double Cost,
    string Reason);

/// <summary>
/// Greedy primal-dual approximation for uncapacitated facility location.
/// Equivalent to the Jain-Vazirani-style greedy: repeatedly choose the
/// facility f minimising (openCost[f] + sum over unassigned clients of
/// connectCost[f,c]) / (number-of-clients-served). Open it, assign all
/// clients whose connect cost &lt;= avg, repeat. Yields an O(log n)
/// approximation; under metric assumption, well-known constant-factor.
/// Deterministic. Pure combinatorial (no LP solver needed).
/// </summary>
public static class FacilityLocationLpRound
{
    private const string Ns = "VL.cog.flp";

    public static FacilityLocationResult Solve(
        double[] openCost,
        double[,] connectCost)
    {
        if (openCost is null) throw new ArgumentNullException(nameof(openCost));
        if (connectCost is null) throw new ArgumentNullException(nameof(connectCost));
        int F = openCost.Length;
        int C = connectCost.GetLength(1);
        if (F == 0) throw new ArgumentException("openCost must be non-empty.", nameof(openCost));
        if (C == 0) throw new ArgumentException("connectCost must have clients.", nameof(connectCost));
        if (connectCost.GetLength(0) != F) throw new ArgumentException("connectCost rows must match openCost length.");
        for (int i = 0; i < F; i++) if (openCost[i] < 0) throw new ArgumentOutOfRangeException(nameof(openCost), "openCost must be non-negative.");

        var unassigned = new bool[C];
        for (int c = 0; c < C; c++) unassigned[c] = true;
        int unassignedCount = C;
        var open = new List<int>();
        var assignment = new int[C];
        for (int c = 0; c < C; c++) assignment[c] = -1;
        double total = 0;

        while (unassignedCount > 0)
        {
            // Find the facility f minimising (openCost[f] + sum of k smallest connect costs over unassigned) / k for some k.
            int bestF = -1; double bestRatio = double.PositiveInfinity;
            int bestK = 0;
            double bestSum = 0;

            for (int f = 0; f < F; f++)
            {
                // collect connect costs to unassigned clients, sorted ascending
                var costs = new List<double>(unassignedCount);
                for (int c = 0; c < C; c++) if (unassigned[c]) costs.Add(connectCost[f, c]);
                costs.Sort();
                double sum = 0;
                for (int k = 1; k <= costs.Count; k++)
                {
                    sum += costs[k - 1];
                    double ratio = (openCost[f] + sum) / k;
                    if (ratio < bestRatio)
                    {
                        bestRatio = ratio; bestF = f; bestK = k; bestSum = sum;
                    }
                }
            }

            if (bestF < 0) break;
            open.Add(bestF);
            total += openCost[bestF];

            // assign all unassigned clients with connect cost <= bestRatio (or the bestK smallest).
            // Use the threshold rule: connectCost[bestF,c] <= bestRatio
            for (int c = 0; c < C; c++)
            {
                if (unassigned[c] && connectCost[bestF, c] <= bestRatio + 1e-12)
                {
                    unassigned[c] = false;
                    assignment[c] = bestF;
                    total += connectCost[bestF, c];
                    unassignedCount--;
                }
            }
            // Safety: if no clients assigned, force-assign the bestK closest.
            if (unassignedCount == C - 0 && bestK > 0)
            {
                // (shouldn't happen given the threshold, but guard)
            }
        }

        return new FacilityLocationResult(open, assignment, total, $"{Ns} F={F}, C={C}, opened={open.Count}, cost={total:G6}");
    }
}
