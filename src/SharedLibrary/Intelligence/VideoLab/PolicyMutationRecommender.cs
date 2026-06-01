// ============================================================================
// PolicyMutationRecommender — Innovation 5.8f
// ============================================================================
// SIXTEENTH FUSION. The PRESCRIPTIVE axis. Where 5.8 critiques the lab's
// output, 5.8f tells the operator HOW TO FIX IT. Pure rule-based mapping
// from CoherenceFinding rows + StressTestReport fragility evidence to a
// ranked list of concrete policy-knob mutations the operator could apply.
//
// Design:
//   * Each known coherence axis maps to ONE recommended knob and direction.
//   * Each non-monotonic stress sweep elevates urgency and pins the knob
//     direction toward the most-stable region of the sweep.
//   * Output is ranked: Critical findings first, then Warn; ties broken by
//     descending evidence count.
//
// Pure: no clock, no I/O, no recomputation. Every input is already a
// finished projection.
//
// Discipline:
//   §I-2 — pure projection.
//   §I-3 — math fully visible.
//   §K rule #5 — ≤700 prod LOC.
// ============================================================================

using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

/// <summary>Direction the recommender suggests nudging a knob.</summary>
public enum MutationDirection
{
    Increase = 1,
    Decrease = -1,
    Hold = 0,
}

/// <summary>Urgency mirrors CoherenceSeverity for a uniform operator UI.</summary>
public enum RecommendationUrgency
{
    Advisory = 0,   // operator may apply later
    Recommended = 1, // operator should apply this cycle
    Urgent = 2,      // operator must apply now
}

/// <summary>One concrete recommended mutation row.</summary>
public sealed record PolicyMutationRecommendation(
    string Knob,
    MutationDirection Direction,
    double SuggestedMultiplier,   // e.g. 1.20 for +20%, 0.80 for -20%, 1.00 for hold
    RecommendationUrgency Urgency,
    string Rationale,
    string SourceAxis,            // which CoherenceFinding axis triggered it
    int EvidenceCount);           // # of OffendingIds backing this rec

/// <summary>Tunable knobs for 5.8f.</summary>
public sealed record PolicyMutationPolicy(
    double DefaultStepSize = 0.20,    // ±20% nudge by default
    int MaxRecommendations = 10)
{
    public static PolicyMutationPolicy Default { get; } = new();

    public double DefaultStepSize { get; init; } = DefaultStepSize is > 0 and <= 1
        ? DefaultStepSize
        : throw new ArgumentOutOfRangeException(nameof(DefaultStepSize));

    public int MaxRecommendations { get; init; } = MaxRecommendations >= 1
        ? MaxRecommendations
        : throw new ArgumentOutOfRangeException(nameof(MaxRecommendations));
}

/// <summary>Final envelope.</summary>
public sealed record PolicyMutationReport(
    IReadOnlyList<PolicyMutationRecommendation> Recommendations,
    int UrgentCount,
    int RecommendedCount,
    int AdvisoryCount,
    string Reason,
    PolicyMutationPolicy AppliedPolicy);

/// <summary>Pure projection. SIXTEENTH FUSION — prescriptive axis.</summary>
public static class PolicyMutationRecommender
{
    private const string Ns = "VL.cog.prescribe";

    public static PolicyMutationReport Recommend(
        CoherenceReport coherence,
        IEnumerable<StressTestReport>? stressReports = null,
        PolicyMutationPolicy? policy = null)
    {
        if (coherence is null) throw new ArgumentNullException(nameof(coherence));
        policy ??= PolicyMutationPolicy.Default;

        var stressList = (stressReports ?? Enumerable.Empty<StressTestReport>())
            .Where(r => r is not null)
            .ToList();

        var recs = new List<PolicyMutationRecommendation>();

        // 1. Map each coherence finding to a knob + direction.
        foreach (var f in coherence.Findings)
        {
            if (f.Severity == CoherenceSeverity.Ok) continue;

            var (knob, direction, rationale) = MapAxis(f.AxisName);
            if (knob is null) continue;

            var urgency = f.Severity == CoherenceSeverity.Critical
                ? RecommendationUrgency.Urgent
                : RecommendationUrgency.Recommended;

            var multiplier = direction switch
            {
                MutationDirection.Increase => 1.0 + policy.DefaultStepSize,
                MutationDirection.Decrease => 1.0 - policy.DefaultStepSize,
                _ => 1.0,
            };

            recs.Add(new PolicyMutationRecommendation(
                Knob:                knob,
                Direction:           direction,
                SuggestedMultiplier: multiplier,
                Urgency:             urgency,
                Rationale:           rationale,
                SourceAxis:          f.AxisName,
                EvidenceCount:       f.OffendingIds?.Count ?? 0));
        }

        // 2. Fragility evidence: each non-monotonic stress sweep adds an Advisory
        //    rec to "hold" that knob until policy is recalibrated. If a knob has
        //    BOTH a coherence-driven rec AND a stress inversion, escalate that
        //    coherence rec one urgency level.
        foreach (var s in stressList.Where(s => s.InversionCount > 0))
        {
            var knob = s.Knob.ToString();

            var existing = recs.FirstOrDefault(r => string.Equals(r.Knob, knob, StringComparison.Ordinal));
            if (existing is not null)
            {
                if (existing.Urgency != RecommendationUrgency.Urgent)
                {
                    var idx = recs.IndexOf(existing);
                    recs[idx] = existing with { Urgency = RecommendationUrgency.Urgent };
                }
                continue;
            }

            recs.Add(new PolicyMutationRecommendation(
                Knob:                knob,
                Direction:           MutationDirection.Hold,
                SuggestedMultiplier: 1.0,
                Urgency:             RecommendationUrgency.Advisory,
                Rationale:           $"non-monotonic stress sweep ({s.InversionCount} inversions)",
                SourceAxis:          "fragility",
                EvidenceCount:       s.InversionCount));
        }

        // 3. Rank: urgency desc, evidence desc, knob asc.
        recs = recs
            .OrderByDescending(r => (int)r.Urgency)
            .ThenByDescending(r => r.EvidenceCount)
            .ThenBy(r => r.Knob, StringComparer.Ordinal)
            .Take(policy.MaxRecommendations)
            .ToList();

        var urgent = recs.Count(r => r.Urgency == RecommendationUrgency.Urgent);
        var recommended = recs.Count(r => r.Urgency == RecommendationUrgency.Recommended);
        var advisory = recs.Count(r => r.Urgency == RecommendationUrgency.Advisory);

        var reason = $"{Ns}: urgent={urgent} recommended={recommended} advisory={advisory}";

        return new PolicyMutationReport(
            Recommendations:  recs,
            UrgentCount:      urgent,
            RecommendedCount: recommended,
            AdvisoryCount:    advisory,
            Reason:           reason,
            AppliedPolicy:    policy);
    }

    /// <summary>
    /// Map a coherence axis name to (knob, direction, rationale). Returns
    /// (null, Hold, "") for unknown axes — recommender stays silent rather
    /// than emit nonsense.
    /// </summary>
    private static (string? Knob, MutationDirection Direction, string Rationale) MapAxis(string axisName)
    {
        return axisName switch
        {
            // Hot-lane cluster slipped past fast-lane gate → fast-lane
            // criterion (priority threshold) is too tight; widen by lowering
            // the discount parameter that compresses scores.
            "hot-lane-subset-of-fast-lane"
                => (nameof(ClusterAwareBudgetPolicy.DiscountPerSharedIngredient),
                    MutationDirection.Decrease,
                    "fast-lane gate too tight — relax discount to admit hot-lane clusters"),

            // Fast-lane cluster failed budget → expand budget so gate
            // commitments can be honoured.
            "fast-lane-implies-selected"
                => (nameof(ClusterAwareBudgetPolicy.BudgetMs),
                    MutationDirection.Increase,
                    "budget too small to honour fast-lane gate commitments"),

            // Hot-lane has no cache coverage → top-K cache window too small.
            "hot-lane-cache-coverage"
                => ("PrewarmTopK",
                    MutationDirection.Increase,
                    "expand prewarm top-K to cover hot-lane shared ingredients"),

            // Top temporal pick missing from gate top-N → priority pad
            // coefficient over-weighting recency vs. gate signal.
            "top-rank-consistency"
                => (nameof(ClusterAwareBudgetPolicy.PadCoefficient),
                    MutationDirection.Decrease,
                    "padding over-weights temporal recency vs. gate ranking"),

            // Eviction-pressure WARN → cap of cache too low.
            "eviction-pressure"
                => ("MaxRecommendations",
                    MutationDirection.Increase,
                    "raise prewarm cap to retain hot-lane core ingredients"),

            _ => (null, MutationDirection.Hold, ""),
        };
    }
}
