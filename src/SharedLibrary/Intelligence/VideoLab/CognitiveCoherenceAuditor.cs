// ============================================================================
// CognitiveCoherenceAuditor — Innovation 5.8
// ============================================================================
// FIRST self-audit primitive in the cognitive video lab. Every prior projector
// COMPUTES something; 5.8 GRADES something. Pure projection over the full
// stack of already-projected reports — no recomputation, no I/O, no clock.
//
// Tenth fusion. The lab's first FOUR-primitive projection:
//   ClusterAwareBudgetPlan         (5.5d)
//   GateAwareClusterPriorityReport (5.7c6)
//   TemporalHotLaneReport          (5.7c6d)
//   GateAwarePrewarmReport         (5.7c6e)
//
// Emits a CoherenceReport whose findings answer five cross-projection
// invariant questions:
//
//   1. Hot-lane ⊆ Fast-lane            — every 5.7c6d-boosted cluster MUST
//                                        be 5.7c6-fast-laned.
//   2. Fast-lane ⇒ Selected            — every 5.7c6 fast-laned cluster MUST
//                                        sit on 5.5d's selected list.
//   3. Hot-lane cache coverage         — every hot-lane cluster MUST have at
//                                        least one of its SharedIngredients
//                                        in 5.7c6e's top-K rows.
//   4. Top-rank consistency            — top-1 by TemporalBoostedPriority
//                                        MUST appear in top-N by
//                                        GateBoostedPriority (default N=3).
//   5. Eviction-pressure check         — if HotLaneCoreIngredientCount
//                                        exceeds 5.7c6e's MaxRecommendations,
//                                        WARN (some hot-lane assets WILL be
//                                        evicted under steady state).
//
// Severity ladder: OK < Warn < Critical. Aggregated OverallSeverity = max.
// Operator dashboard surfaces this as a single green/yellow/red lab-health
// pill — first system-level health signal.
//
// Discipline:
//   §I-2 — pure projection only.
//   §I-3 — math fully visible; NO clock anywhere.
//   §K rule #5 — additive, ≤700 prod LOC.
// ============================================================================

using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

/// <summary>Severity of a coherence finding. Operator dashboard maps these to green/yellow/red.</summary>
public enum CoherenceSeverity
{
    Ok = 0,
    Warn = 1,
    Critical = 2,
}

/// <summary>One coherence finding row.</summary>
public sealed record CoherenceFinding(
    string AxisName,
    CoherenceSeverity Severity,
    string Description,
    IReadOnlyList<string> OffendingIds,
    string RelatedPrimitive);

/// <summary>Tunable knobs for 5.8.</summary>
public sealed record CoherencePolicy(
    int TopRankN = 3,
    int HotLaneCacheCoverageK = 10)
{
    public static CoherencePolicy Default { get; } = new();

    public int TopRankN { get; init; } = TopRankN >= 1
        ? TopRankN
        : throw new ArgumentOutOfRangeException(nameof(TopRankN));

    public int HotLaneCacheCoverageK { get; init; } = HotLaneCacheCoverageK >= 1
        ? HotLaneCacheCoverageK
        : throw new ArgumentOutOfRangeException(nameof(HotLaneCacheCoverageK));
}

/// <summary>Final coherence envelope.</summary>
public sealed record CoherenceReport(
    IReadOnlyList<CoherenceFinding> Findings,
    CoherenceSeverity OverallSeverity,
    int OkCount,
    int WarnCount,
    int CriticalCount,
    string Reason,
    CoherencePolicy AppliedPolicy);

/// <summary>
/// Pure projection. TENTH FUSION, FIRST self-audit primitive. Cross-checks
/// 5.5d × 5.7c6 × 5.7c6d × 5.7c6e for mutual consistency.
/// </summary>
public static class CognitiveCoherenceAuditor
{
    private const string Ns = "VL.cog.coherence";

    public static CoherenceReport Audit(
        ClusterAwareBudgetPlan plan,
        GateAwareClusterPriorityReport gateReport,
        TemporalHotLaneReport hotLaneReport,
        GateAwarePrewarmReport prewarmReport,
        CoherencePolicy? policy = null)
    {
        if (plan is null) throw new ArgumentNullException(nameof(plan));
        if (gateReport is null) throw new ArgumentNullException(nameof(gateReport));
        if (hotLaneReport is null) throw new ArgumentNullException(nameof(hotLaneReport));
        if (prewarmReport is null) throw new ArgumentNullException(nameof(prewarmReport));
        policy ??= CoherencePolicy.Default;

        var findings = new List<CoherenceFinding>(capacity: 5);

        var fastLaneSet = gateReport.FastLaneClusterIds?.ToHashSet() ?? new HashSet<int>();
        var hotLaneSet = hotLaneReport.HotLaneClusterIds?.ToHashSet() ?? new HashSet<int>();
        var selectedSet = plan.SelectedClusterIds?.ToHashSet() ?? new HashSet<int>();

        // ── Axis 1: Hot-lane ⊆ Fast-lane invariant ─────────────────────────
        var hotNotFast = hotLaneSet.Where(id => !fastLaneSet.Contains(id))
                                   .OrderBy(id => id)
                                   .Select(id => id.ToString(System.Globalization.CultureInfo.InvariantCulture))
                                   .ToList();
        if (hotNotFast.Count == 0)
        {
            findings.Add(new CoherenceFinding(
                AxisName:         "hot-lane-subset-of-fast-lane",
                Severity:         CoherenceSeverity.Ok,
                Description:      $"{Ns}: every hot-lane cluster ({hotLaneSet.Count}) is fast-laned.",
                OffendingIds:     Array.Empty<string>(),
                RelatedPrimitive: "5.7c6 ↔ 5.7c6d"));
        }
        else
        {
            findings.Add(new CoherenceFinding(
                AxisName:         "hot-lane-subset-of-fast-lane",
                Severity:         CoherenceSeverity.Critical,
                Description:      $"{Ns}: {hotNotFast.Count} hot-lane cluster(s) are NOT fast-laned (gate-axis broken).",
                OffendingIds:     hotNotFast,
                RelatedPrimitive: "5.7c6 ↔ 5.7c6d"));
        }

        // ── Axis 2: Fast-lane ⇒ Selected by budget ─────────────────────────
        var fastNotSelected = fastLaneSet.Where(id => !selectedSet.Contains(id))
                                         .OrderBy(id => id)
                                         .Select(id => id.ToString(System.Globalization.CultureInfo.InvariantCulture))
                                         .ToList();
        if (fastNotSelected.Count == 0)
        {
            findings.Add(new CoherenceFinding(
                AxisName:         "fast-lane-implies-selected",
                Severity:         CoherenceSeverity.Ok,
                Description:      $"{Ns}: every fast-lane cluster ({fastLaneSet.Count}) is budget-selected.",
                OffendingIds:     Array.Empty<string>(),
                RelatedPrimitive: "5.5d ↔ 5.7c6"));
        }
        else
        {
            findings.Add(new CoherenceFinding(
                AxisName:         "fast-lane-implies-selected",
                Severity:         CoherenceSeverity.Critical,
                Description:      $"{Ns}: {fastNotSelected.Count} fast-lane cluster(s) are NOT budget-selected (selection invariant broken).",
                OffendingIds:     fastNotSelected,
                RelatedPrimitive: "5.5d ↔ 5.7c6"));
        }

        // ── Axis 3: Hot-lane cache prewarm coverage ────────────────────────
        // For each hot-lane cluster, at least one of its SharedIngredients
        // must appear in the top-K rows of 5.7c6e.
        var topKIds = (prewarmReport.Recommendations ?? Array.Empty<GateAwarePrewarmRecommendation>())
            .Take(policy.HotLaneCacheCoverageK)
            .Select(r => r.IngredientId)
            .ToHashSet(StringComparer.Ordinal);

        var clustersByIdForCoverage = (plan.AffinityReport?.Clusters
            ?? (IReadOnlyList<JobAffinityCluster>)Array.Empty<JobAffinityCluster>())
            .ToDictionary(c => c.ClusterId);

        var uncoveredHotLane = new List<string>();
        foreach (var hotId in hotLaneSet.OrderBy(id => id))
        {
            if (hotId < 0) continue; // synthetic singletons have no shared ingredients
            if (!clustersByIdForCoverage.TryGetValue(hotId, out var cluster)) continue;
            var shared = cluster.SharedIngredients;
            if (shared is null || shared.Count == 0) continue;
            var anyCovered = shared.Any(s => topKIds.Contains(s));
            if (!anyCovered)
                uncoveredHotLane.Add(hotId.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }

        if (uncoveredHotLane.Count == 0)
        {
            findings.Add(new CoherenceFinding(
                AxisName:         "hot-lane-cache-coverage",
                Severity:         CoherenceSeverity.Ok,
                Description:      $"{Ns}: every hot-lane cluster has ≥1 shared ingredient in top-{policy.HotLaneCacheCoverageK} of 5.7c6e.",
                OffendingIds:     Array.Empty<string>(),
                RelatedPrimitive: "5.7c6d ↔ 5.7c6e"));
        }
        else
        {
            findings.Add(new CoherenceFinding(
                AxisName:         "hot-lane-cache-coverage",
                Severity:         CoherenceSeverity.Critical,
                Description:      $"{Ns}: {uncoveredHotLane.Count} hot-lane cluster(s) have NO shared ingredient in top-{policy.HotLaneCacheCoverageK} prewarm rows (dispatching first, cache cold).",
                OffendingIds:     uncoveredHotLane,
                RelatedPrimitive: "5.7c6d ↔ 5.7c6e"));
        }

        // ── Axis 4: Top-rank consistency ───────────────────────────────────
        // top-1 by TemporalBoostedPriority must appear in top-N by GateBoostedPriority.
        var temporalRankings = hotLaneReport.Rankings ?? (IReadOnlyList<TemporalHotLaneRanking>)Array.Empty<TemporalHotLaneRanking>();
        var gateRankings = gateReport.Rankings ?? (IReadOnlyList<GateAwareClusterRanking>)Array.Empty<GateAwareClusterRanking>();

        if (temporalRankings.Count == 0 || gateRankings.Count == 0)
        {
            findings.Add(new CoherenceFinding(
                AxisName:         "top-rank-consistency",
                Severity:         CoherenceSeverity.Ok,
                Description:      $"{Ns}: top-rank consistency vacuous (one or both axes empty).",
                OffendingIds:     Array.Empty<string>(),
                RelatedPrimitive: "5.7c6 ↔ 5.7c6d"));
        }
        else
        {
            var topTemporal = temporalRankings
                .OrderByDescending(r => r.TemporalBoostedPriority)
                .ThenBy(r => r.ClusterId)
                .First();
            var topNGate = gateRankings
                .OrderByDescending(r => r.GateBoostedPriority)
                .ThenBy(r => r.ClusterId)
                .Take(policy.TopRankN)
                .Select(r => r.ClusterId)
                .ToHashSet();
            if (topNGate.Contains(topTemporal.ClusterId))
            {
                findings.Add(new CoherenceFinding(
                    AxisName:         "top-rank-consistency",
                    Severity:         CoherenceSeverity.Ok,
                    Description:      $"{Ns}: top-temporal cluster {topTemporal.ClusterId} is within top-{policy.TopRankN} on the gate axis.",
                    OffendingIds:     Array.Empty<string>(),
                    RelatedPrimitive: "5.7c6 ↔ 5.7c6d"));
            }
            else
            {
                findings.Add(new CoherenceFinding(
                    AxisName:         "top-rank-consistency",
                    Severity:         CoherenceSeverity.Warn,
                    Description:      $"{Ns}: top-temporal cluster {topTemporal.ClusterId} is OUTSIDE top-{policy.TopRankN} on the gate axis (temporal boost disagrees with gate ranking).",
                    OffendingIds:     new[] { topTemporal.ClusterId.ToString(System.Globalization.CultureInfo.InvariantCulture) },
                    RelatedPrimitive: "5.7c6 ↔ 5.7c6d"));
            }
        }

        // ── Axis 5: Eviction-pressure check ────────────────────────────────
        var hotLaneCoreCount = prewarmReport.HotLaneCoreIngredientCount;
        var prewarmCap = prewarmReport.AppliedPolicy?.MaxRecommendations ?? int.MaxValue;
        if (hotLaneCoreCount <= prewarmCap)
        {
            findings.Add(new CoherenceFinding(
                AxisName:         "eviction-pressure",
                Severity:         CoherenceSeverity.Ok,
                Description:      $"{Ns}: hot-lane core ({hotLaneCoreCount}) fits inside 5.7c6e cap ({prewarmCap}).",
                OffendingIds:     Array.Empty<string>(),
                RelatedPrimitive: "5.7c6e"));
        }
        else
        {
            findings.Add(new CoherenceFinding(
                AxisName:         "eviction-pressure",
                Severity:         CoherenceSeverity.Warn,
                Description:      $"{Ns}: hot-lane core ({hotLaneCoreCount}) exceeds 5.7c6e cap ({prewarmCap}); some hot-lane assets WILL be evicted.",
                OffendingIds:     Array.Empty<string>(),
                RelatedPrimitive: "5.7c6e"));
        }

        var okCount = findings.Count(f => f.Severity == CoherenceSeverity.Ok);
        var warnCount = findings.Count(f => f.Severity == CoherenceSeverity.Warn);
        var critCount = findings.Count(f => f.Severity == CoherenceSeverity.Critical);

        var overall = critCount > 0 ? CoherenceSeverity.Critical
                    : warnCount > 0 ? CoherenceSeverity.Warn
                    : CoherenceSeverity.Ok;

        var reason = $"{Ns}: audited 4 primitives; findings={findings.Count} ok={okCount} warn={warnCount} crit={critCount}";

        return new CoherenceReport(
            Findings:         findings,
            OverallSeverity:  overall,
            OkCount:          okCount,
            WarnCount:        warnCount,
            CriticalCount:    critCount,
            Reason:           reason,
            AppliedPolicy:    policy);
    }
}
