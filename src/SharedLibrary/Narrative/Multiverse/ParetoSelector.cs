using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Narrative.Multiverse;

/// <summary>
/// BNOS Commit 17 — Pareto-frontier selector.
///
/// <para>
/// Drops variants strictly dominated by another, then picks the highest
/// <see cref="MultiObjectiveScore.Weighted"/> survivor. Tie-break is the
/// candidate's order in the input list (deterministic; no random / no clock).
/// </para>
/// </summary>
public static class ParetoSelector
{
    /// <summary>Output of <see cref="Select"/>.</summary>
    public sealed record Selection(
        GraphVariant Variant,
        MultiObjectiveScore Score,
        double WeightedScore,
        IReadOnlyList<GraphVariant> Frontier);

    /// <summary>
    /// Returns <c>null</c> when <paramref name="candidates"/> is empty.
    /// </summary>
    public static Selection? Select(
        IReadOnlyList<(GraphVariant Variant, MultiObjectiveScore Score)> candidates,
        MultiObjectiveWeights weights)
    {
        ArgumentNullException.ThrowIfNull(candidates);
        ArgumentNullException.ThrowIfNull(weights);
        if (candidates.Count == 0) return null;

        var frontier = new List<(GraphVariant Variant, MultiObjectiveScore Score)>();
        for (int i = 0; i < candidates.Count; i++)
        {
            var (vi, si) = candidates[i];
            var dominated = false;
            for (int j = 0; j < candidates.Count; j++)
            {
                if (i == j) continue;
                if (candidates[j].Score.Dominates(si)) { dominated = true; break; }
            }
            if (!dominated) frontier.Add((vi, si));
        }

        // Highest weighted score wins; stable on input order.
        var best = frontier
            .Select((c, idx) => (c.Variant, c.Score, Weighted: c.Score.Weighted(weights), Index: idx))
            .OrderByDescending(x => x.Weighted)
            .ThenBy(x => x.Index)
            .First();

        return new Selection(best.Variant, best.Score, best.Weighted, frontier.Select(c => c.Variant).ToList().AsReadOnly());
    }
}
