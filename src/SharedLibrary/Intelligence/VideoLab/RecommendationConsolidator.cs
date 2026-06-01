// ============================================================================
// RecommendationConsolidator — Innovation 5.8j
// ============================================================================
// TWENTIETH FUSION. The MERGE axis. Multiple audit cycles produce overlapping
// recommendations. 5.8j collapses recommendations that target the same knob
// into a single canonical row using GEOMETRIC MEAN of multipliers (correct
// composition for chained relative changes), preserves the highest urgency,
// and flags conflicting directions (e.g. one batch wants BudgetMs +20%,
// another wants -20%).
//
// Pure: no clock, no I/O.
// ============================================================================

using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record ConsolidatedRecommendation(
    string Knob,
    MutationDirection NetDirection,
    double GeometricMeanMultiplier,
    RecommendationUrgency Urgency,
    int InputCount,
    bool HasDirectionalConflict,
    string Rationale);

public sealed record RecommendationConsolidationReport(
    IReadOnlyList<ConsolidatedRecommendation> Consolidated,
    int InputCount,
    int OutputCount,
    int ConflictCount,
    string Reason);

public static class RecommendationConsolidator
{
    private const string Ns = "VL.cog.consolidate";

    public static RecommendationConsolidationReport Consolidate(
        IEnumerable<PolicyMutationRecommendation> recommendations)
    {
        if (recommendations is null) throw new ArgumentNullException(nameof(recommendations));

        var input = recommendations.Where(r => r is not null).ToList();
        var groups = input
            .GroupBy(r => r.Knob, StringComparer.Ordinal)
            .OrderBy(g => g.Key, StringComparer.Ordinal);

        var rows = new List<ConsolidatedRecommendation>();
        int conflicts = 0;

        foreach (var grp in groups)
        {
            var list = grp.ToList();

            // Geometric mean of multipliers — guarded against zero/negative.
            double logSum = 0.0;
            int valid = 0;
            foreach (var r in list)
            {
                if (r.SuggestedMultiplier > 0)
                {
                    logSum += Math.Log(r.SuggestedMultiplier);
                    valid++;
                }
            }
            var gm = valid == 0 ? 1.0 : Math.Exp(logSum / valid);

            var distinctDirs = list.Select(r => r.Direction).Distinct().ToList();
            var hasConflict = distinctDirs.Contains(MutationDirection.Increase)
                              && distinctDirs.Contains(MutationDirection.Decrease);
            if (hasConflict) conflicts++;

            // Net direction: from geometric-mean magnitude.
            var net = gm > 1.0 ? MutationDirection.Increase
                    : gm < 1.0 ? MutationDirection.Decrease
                    : MutationDirection.Hold;

            // Highest urgency wins.
            var urgency = list.Max(r => r.Urgency);

            var rationale = hasConflict
                ? $"conflict: {list.Count} recs across opposing directions; net gm={gm:F3}"
                : $"merged {list.Count} rec(s); gm={gm:F3}";

            rows.Add(new ConsolidatedRecommendation(
                Knob:                     grp.Key,
                NetDirection:             net,
                GeometricMeanMultiplier:  gm,
                Urgency:                  urgency,
                InputCount:               list.Count,
                HasDirectionalConflict:   hasConflict,
                Rationale:                rationale));
        }

        return new RecommendationConsolidationReport(
            Consolidated:  rows,
            InputCount:    input.Count,
            OutputCount:   rows.Count,
            ConflictCount: conflicts,
            Reason:        $"{Ns}: in={input.Count} out={rows.Count} conflicts={conflicts}");
    }
}
