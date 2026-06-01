// VL.cog.gate.prewarm — Innovation 5.7c6e:
//   gate-aware prewarm projector — NINTH FUSION compounding three primitives
//   along the cache axis:
//
//     5.7c6d (TemporalHotLaneReport — HotLaneClusterIds)
//        ↓
//     5.5d6  (ClusterInformedPrewarmReport — already cluster-core-aware)
//        ↓
//     5.3    (AssetPrewarmPredictor — recency/cohabitant ranking, embedded inside 5.5d6)
//
// 5.5d6 already promotes shared-cluster-core ingredients above singleton-job
// assets. But a "cluster-core" ingredient inside a HOT-LANE cluster is even
// more critical than the same ingredient inside a non-hot-lane cluster:
//   • Hot-lane clusters dispatch FIRST per 5.7c6d's TemporalBoostedPriority
//     ordering, so a cache miss on their shared assets is the most-exposed
//     source of wall-clock-to-publish slippage.
//   • A cold-load on a hot-lane cluster member happens BEFORE non-hot-lane
//     renders even start, so it directly bites the publish deadline.
//
// 5.7c6e re-ranks 5.5d6's existing recommendations with a new top tier:
//
//   Rank 0 — HotLaneCore: ingredient appears in ≥1 hot-lane cluster's
//            SharedIngredients (looked up via plan.AffinityReport).
//   Rank 1 — ClusterCore (non-hot-lane): inner 5.5d6 rank 0 demoted by one.
//   Rank 2 — DirectlyQueued: inner 5.5d6 rank 1 demoted by one.
//   Rank 3 — Inferred: inner 5.5d6 rank 2 demoted by one.
//
// Sort: GateAwarePriorityRank asc, Score desc, IngredientId ordinal asc.
// Cap at MaxRecommendations (default 100, mirrors 5.5d6's default).
//
// PURE PROJECTION — no re-execution of 5.3, 5.5d6, or 5.7c6d. Inputs are the
// already-computed reports + the source plan (still needed for cluster→
// SharedIngredients lookup; the gate/temporal reports don't carry that data).
//
// Locked properties:
//
//   1. PURE — same prewarmReport + hotLaneReport + plan + policy → same report.
//   2. RANK MONOTONICITY — every output rank ≥ 0 and ≤ 3; HotLaneCore strictly
//      below ClusterCore strictly below DirectlyQueued strictly below Inferred.
//   3. NO HOT-LANE → no Rank-0 rows; report degenerates to the inner 5.5d6
//      ranking shifted by +1 across the board.
//   4. HOT-LANE COVERAGE — every ingredient that appears in any hot-lane
//      cluster's SharedIngredients surfaces at Rank 0 (even if it had no
//      historical usage and was a newcomer in 5.5d6).
//   5. EMPTY PREWARM REPORT (no recommendations) + non-empty hot-lane → still
//      surfaces hot-lane core ingredients (5.5d6's "newcomer" rule extends).
//   6. DETERMINISTIC ordering by (Rank asc, Score desc, IngredientId ordinal asc).
//   7. POLICY VALIDATION — MaxRecommendations ≥ 1.
//   8. INNER REPORT PASS-THROUGH — full ClusterInformedPrewarmReport + full
//      TemporalHotLaneReport surfaced for diagnostic transparency.
//   9. NO-CLOCK — projector uses no DateTimeOffset.UtcNow anywhere; all
//      time-sensitive data flows in through the already-projected reports.

using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

/// <summary>One gate-aware prewarm recommendation row.</summary>
public sealed record GateAwarePrewarmRecommendation(
    string IngredientId,
    double Score,
    int GateAwarePriorityRank,         // 0=hot-lane core, 1=cluster-core, 2=direct, 3=inferred
    bool InHotLaneCore,
    int HotLaneClusterAppearances,     // count of hot-lane clusters whose SharedIngredients contains this
    int OriginalRank,                  // the inner 5.5d6 ClusterPriorityRank (0..2 or -1 if newcomer-from-hotlane)
    double OriginalScore,
    bool InSharedClusterCore,
    bool DirectlyQueued,
    int RecencyCount,
    int CoOccurrenceJobCount,
    string Reason);

/// <summary>Tunable knob set for 5.7c6e.</summary>
public sealed record GateAwarePrewarmPolicy(int MaxRecommendations = 100)
{
    public static GateAwarePrewarmPolicy Default { get; } = new();

    public int MaxRecommendations { get; init; } = MaxRecommendations >= 1
        ? MaxRecommendations
        : throw new ArgumentOutOfRangeException(nameof(MaxRecommendations));
}

/// <summary>Final envelope — wraps both inner reports plus gate-aware re-ranking.</summary>
public sealed record GateAwarePrewarmReport(
    ClusterInformedPrewarmReport InnerPrewarmReport,
    TemporalHotLaneReport InnerHotLaneReport,
    int HotLaneCoreIngredientCount,
    int RecommendationCount,
    IReadOnlyList<GateAwarePrewarmRecommendation> Recommendations,
    string Reason,
    GateAwarePrewarmPolicy AppliedPolicy);

/// <summary>Pure projection. NINTH FUSION: 5.7c6d → 5.5d6 → 5.3 along cache axis.</summary>
public static class GateAwarePrewarmProjector
{
    private const string Ns = "VL.cog.gate.prewarm";

    public static GateAwarePrewarmReport Project(
        ClusterInformedPrewarmReport prewarmReport,
        TemporalHotLaneReport hotLaneReport,
        ClusterAwareBudgetPlan plan,
        GateAwarePrewarmPolicy? policy = null)
    {
        if (prewarmReport is null) throw new ArgumentNullException(nameof(prewarmReport));
        if (hotLaneReport is null) throw new ArgumentNullException(nameof(hotLaneReport));
        if (plan is null) throw new ArgumentNullException(nameof(plan));
        policy ??= GateAwarePrewarmPolicy.Default;

        // ── Step 1: collect hot-lane core ingredients across hot-lane clusters ──
        var hotLaneIds = new HashSet<int>(hotLaneReport.HotLaneClusterIds);
        var hotLaneCoreCounts = new Dictionary<string, int>(StringComparer.Ordinal);

        if (hotLaneIds.Count > 0)
        {
            var realClustersById = plan.AffinityReport.Clusters.ToDictionary(c => c.ClusterId);
            foreach (var clusterId in hotLaneIds)
            {
                // Hot-lane requires WasSelectedByBudget AND AppliedTemporalBoost > 0.
                // Synthetic singletons have ClusterId < 0 and no SharedIngredients
                // anyway, so they contribute nothing here.
                if (clusterId < 0) continue;
                if (!realClustersById.TryGetValue(clusterId, out var realCluster)) continue;
                foreach (var ing in realCluster.SharedIngredients)
                {
                    hotLaneCoreCounts.TryGetValue(ing, out var cur);
                    hotLaneCoreCounts[ing] = cur + 1;
                }
            }
        }

        // ── Step 2: re-rank existing 5.5d6 rows ────────────────────────────────
        var byId = new Dictionary<string, GateAwarePrewarmRecommendation>(StringComparer.Ordinal);

        foreach (var inner in prewarmReport.Recommendations)
        {
            var inHotLaneCore = hotLaneCoreCounts.TryGetValue(inner.IngredientId, out var hotApp);
            int rank;
            string reason;
            if (inHotLaneCore)
            {
                rank = 0;
                reason = $"{Ns}: hot-lane-core (in {hotApp} hot-lane cluster(s)) — top cache priority";
            }
            else
            {
                // Demote inner ranks by 1: 0→1, 1→2, 2→3.
                rank = inner.ClusterPriorityRank + 1;
                reason = inner.ClusterPriorityRank switch
                {
                    0 => $"{Ns}: cluster-core (non-hot-lane); {inner.Reason}",
                    1 => $"{Ns}: directly-queued; {inner.Reason}",
                    _ => $"{Ns}: inferred-history; {inner.Reason}",
                };
            }

            byId[inner.IngredientId] = new GateAwarePrewarmRecommendation(
                IngredientId:               inner.IngredientId,
                Score:                      inner.Score,
                GateAwarePriorityRank:      rank,
                InHotLaneCore:              inHotLaneCore,
                HotLaneClusterAppearances:  inHotLaneCore ? hotApp : 0,
                OriginalRank:               inner.ClusterPriorityRank,
                OriginalScore:              inner.Score,
                InSharedClusterCore:        inner.InSharedClusterCore,
                DirectlyQueued:             inner.DirectlyQueued,
                RecencyCount:               inner.RecencyCount,
                CoOccurrenceJobCount:       inner.CoOccurrenceJobCount,
                Reason:                     reason);
        }

        // ── Step 3: surface hot-lane-core ingredients NOT present in inner output ──
        // (5.5d6 caps recommendations and may have dropped a hot-lane ingredient
        //  that was below its cap; OR the hot-lane cluster's SharedIngredients
        //  contains a newcomer asset with zero historical usage. Either way,
        //  we MUST surface every hot-lane-core ingredient — they are the most
        //  exposed cache-miss risk in today's render pipeline.)
        foreach (var (ing, appCount) in hotLaneCoreCounts)
        {
            if (byId.ContainsKey(ing)) continue;
            byId[ing] = new GateAwarePrewarmRecommendation(
                IngredientId:               ing,
                Score:                      1.0,
                GateAwarePriorityRank:      0,
                InHotLaneCore:              true,
                HotLaneClusterAppearances:  appCount,
                OriginalRank:               -1,
                OriginalScore:              0.0,
                InSharedClusterCore:        true, // a hot-lane cluster IS a cluster
                DirectlyQueued:             false,
                RecencyCount:               0,
                CoOccurrenceJobCount:       0,
                Reason:                     $"{Ns}: hot-lane-core newcomer (in {appCount} hot-lane cluster(s)); not in inner 5.5d6 output");
        }

        // ── Step 4: rank + cap ─────────────────────────────────────────────────
        var ranked = byId.Values
            .OrderBy(r => r.GateAwarePriorityRank)
            .ThenByDescending(r => r.Score)
            .ThenBy(r => r.IngredientId, StringComparer.Ordinal)
            .Take(policy.MaxRecommendations)
            .ToList();

        var reasonOut =
            $"{Ns}: hot-lane-clusters={hotLaneIds.Count} hot-lane-core-ingredients={hotLaneCoreCounts.Count} "
            + $"inner-recommendations={prewarmReport.RecommendationCount} emitted={ranked.Count}";

        return new GateAwarePrewarmReport(
            InnerPrewarmReport:         prewarmReport,
            InnerHotLaneReport:         hotLaneReport,
            HotLaneCoreIngredientCount: hotLaneCoreCounts.Count,
            RecommendationCount:        ranked.Count,
            Recommendations:            ranked,
            Reason:                     reasonOut,
            AppliedPolicy:              policy);
    }
}
