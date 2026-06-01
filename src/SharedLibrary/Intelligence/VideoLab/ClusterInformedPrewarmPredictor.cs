// VL.cog.cache.cluster — Innovation 5.5d6:
//   cluster-informed prewarm predictor — THIRD AXIS FUSION over
//   5.5d (ClusterAwareBudgetPlanner) and 5.3 (AssetPrewarmPredictor),
//   closing the budget→cache loop end-to-end.
//
// 5.3 predicts which assets to pre-warm in the cache based on:
//   (1) directly queued ingredients (pending jobs), score = 1.0;
//   (2) co-occurrence with pending jobs' ingredients in history;
//   (3) recency in the historical usage window.
//
// But 5.3 has no awareness of 5.5d's CLUSTER decisions. When 5.5d
// selects a cluster, the cluster's `SharedIngredients` are not just
// "needed today" — they're needed REPEATEDLY across multiple jobs
// rendered back-to-back. The cache-priority of those shared assets
// should be STRICTLY HIGHER than singleton-job assets (because evicting
// them mid-cluster forces re-cold-load on every cluster member, not
// just one job).
//
// 5.5d6 layers on top: synthesise pending links from 5.5d's selected
// jobs, run 5.3 underneath for recency/cohabitant signals, then
// promote shared-cluster-core ingredients to a higher PRIORITY RANK
// than direct-queued singletons. Three-tier ranking:
//
//   Rank 0 — InSharedClusterCore: appears in ≥1 selected cluster's
//            SharedIngredients. Score 1.0. Top-priority cache slot.
//   Rank 1 — DirectlyQueued (selected-job direct): appears in some
//            selected job's IngredientIds but NOT in any cluster core.
//            Score 1.0.
//   Rank 2 — Recency/cohabitant inferred from 5.3's residual signals.
//            Score < 1.0.
//
// Final ordering: Rank asc, then Score desc, then IngredientId ordinal asc.
// Cap at `MaxRecommendations`. The full inner `AssetPrewarmReport` is
// surfaced on the output for diagnostic transparency.
//
// Locked properties:
//
//   1. PURE — same plan + candidates + history + nowUtc + policy → same report.
//   2. CLUSTER-CORE > DIRECT > INFERRED — strict rank ordering enforced
//      regardless of underlying scores (a recency-1.0 inferred ingredient
//      NEVER outranks a cluster-core ingredient).
//   3. CLUSTER-CORE COMPLETENESS — every ingredient in any selected
//      cluster's SharedIngredients appears in the recommendations
//      (even if it has zero history — newcomer assets are surfaced).
//   4. CLUSTER APPEARANCES counted across all selected clusters.
//   5. SINGLETON SELECTIONS contribute to "DirectlyQueued" but NEVER
//      to "InSharedClusterCore" (synthetic ClusterId < 0 has no shared core).
//   6. EMPTY PLAN / EMPTY SELECTION → falls through to pure 5.3 behaviour
//      (zero pending links → recency-only recommendations from history).
//   7. INNER REPORT PASS-THROUGH — `InnerReport` is the full 5.3 envelope
//      so callers retain access to the original recency/cohabitant rows.
//   8. DETERMINISTIC — same input produces byte-equal recommendation list.

using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

/// <summary>One cluster-informed prewarm recommendation row.</summary>
public sealed record ClusterInformedPrewarmRecommendation(
    string IngredientId,
    double Score,
    int ClusterPriorityRank,           // 0 = cluster-core, 1 = direct, 2 = inferred
    bool InSharedClusterCore,
    bool DirectlyQueued,
    int ClusterAppearances,            // count of selected clusters whose SharedIngredients contains this
    int RecencyCount,
    int CoOccurrenceJobCount,
    string Reason);

/// <summary>Tunable policy.</summary>
public sealed record ClusterInformedPrewarmPolicy(
    TimeSpan? RecencyWindow = null,
    /// <summary>Default 100 — bigger than 5.3's 50 because clusters surface more candidates.</summary>
    int MaxRecommendations = 100,
    double CoOccurrenceWeight = 0.6,
    double RecencyWeight = 0.4,
    int MinHistoricalAppearances = 2);

/// <summary>Final envelope — wraps the inner 5.3 report plus cluster-informed re-ranking.</summary>
public sealed record ClusterInformedPrewarmReport(
    AssetPrewarmReport InnerReport,
    int ClusterCoreIngredientCount,
    int SelectedJobIngredientCount,
    int RecommendationCount,
    IReadOnlyList<ClusterInformedPrewarmRecommendation> Recommendations,
    string Reason);

/// <summary>Pure budget-aware prewarm predictor. Layers above 5.3, fed by 5.5d.</summary>
public static class ClusterInformedPrewarmPredictor
{
    public static ClusterInformedPrewarmReport Predict(
        ClusterAwareBudgetPlan budgetPlan,
        IEnumerable<ClusterAwareJobCandidate> candidates,
        IEnumerable<IngredientUsageEntry> history,
        DateTimeOffset nowUtc,
        ClusterInformedPrewarmPolicy? policy = null)
    {
        ArgumentNullException.ThrowIfNull(budgetPlan);
        ArgumentNullException.ThrowIfNull(candidates);
        ArgumentNullException.ThrowIfNull(history);
        var p = policy ?? new ClusterInformedPrewarmPolicy();

        if (p.RecencyWindow.HasValue && p.RecencyWindow.Value <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(policy), "RecencyWindow must be > 0.");
        if (p.MaxRecommendations < 1)
            throw new ArgumentOutOfRangeException(nameof(policy), "MaxRecommendations must be ≥ 1.");
        if (p.CoOccurrenceWeight < 0 || p.RecencyWeight < 0)
            throw new ArgumentOutOfRangeException(nameof(policy), "Weights must be ≥ 0.");
        if (p.MinHistoricalAppearances < 1)
            throw new ArgumentOutOfRangeException(nameof(policy), "MinHistoricalAppearances must be ≥ 1.");

        // Index candidates by JobId for ingredient lookup.
        var candById = candidates
            .Where(c => c is not null)
            .GroupBy(c => c.JobId)
            .ToDictionary(g => g.Key, g => g.First());

        // ── Step 1: collect cluster-core ingredients across selected clusters ──
        // Look up each SELECTED ClusterSelection in the AffinityReport to recover
        // its SharedIngredients (synthetic singletons have negative ClusterIds and
        // no entry in AffinityReport — they contribute to DirectlyQueued only).
        var coreCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        var clustersById = budgetPlan.AffinityReport.Clusters
            .ToDictionary(cl => cl.ClusterId);
        foreach (var sel in budgetPlan.ClusterSelections)
        {
            if (!sel.Selected) continue;
            if (sel.ClusterId < 0) continue; // synthetic singleton
            if (!clustersById.TryGetValue(sel.ClusterId, out var realCluster)) continue;
            foreach (var ing in realCluster.SharedIngredients)
            {
                coreCounts.TryGetValue(ing, out var cur);
                coreCounts[ing] = cur + 1;
            }
        }

        // ── Step 2: collect every ingredient referenced by a SELECTED job ──
        var directIngredients = new HashSet<string>(StringComparer.Ordinal);
        var pendingLinks = new List<PendingJobIngredientLink>();
        foreach (var jid in budgetPlan.SelectedJobIds)
        {
            if (!candById.TryGetValue(jid, out var c)) continue;
            if (c.IngredientIds is null) continue;
            foreach (var ing in c.IngredientIds)
            {
                directIngredients.Add(ing);
                pendingLinks.Add(new PendingJobIngredientLink(jid, ing));
            }
        }

        // ── Step 3: run 5.3 underneath using synthetic pending links ──────────
        var innerPolicy = new AssetPrewarmPolicy(
            RecencyWindow:            p.RecencyWindow,
            MaxRecommendations:       Math.Max(p.MaxRecommendations, 1),
            CoOccurrenceWeight:       p.CoOccurrenceWeight,
            RecencyWeight:            p.RecencyWeight,
            MinHistoricalAppearances: p.MinHistoricalAppearances);
        var innerReport = AssetPrewarmPredictor.Predict(
            history:  history,
            pending:  pendingLinks,
            nowUtc:   nowUtc,
            policy:   innerPolicy);

        // ── Step 4: build the unified row set ──────────────────────────────────
        // Start with every inner row, augment with cluster info; then add any
        // cluster-core ingredient that is missing from inner output (newcomer
        // assets with zero history but in today's cluster core).
        var byId = new Dictionary<string, ClusterInformedPrewarmRecommendation>(
            StringComparer.Ordinal);

        foreach (var inner in innerReport.Recommendations)
        {
            var inCore = coreCounts.TryGetValue(inner.IngredientId, out var coreApp);
            var direct = directIngredients.Contains(inner.IngredientId);
            int rank;
            double score;
            string reason;
            if (inCore)
            {
                rank = 0;
                score = 1.0;
                reason = $"Cluster-core (appears in {coreApp} selected cluster(s)).";
            }
            else if (direct)
            {
                rank = 1;
                score = 1.0;
                reason = "Selected-job direct (queued for today's render).";
            }
            else
            {
                rank = 2;
                score = inner.Score;
                reason = $"Inferred via history: {inner.Reason}";
            }

            byId[inner.IngredientId] = new ClusterInformedPrewarmRecommendation(
                IngredientId:         inner.IngredientId,
                Score:                score,
                ClusterPriorityRank:  rank,
                InSharedClusterCore:  inCore,
                DirectlyQueued:       direct,
                ClusterAppearances:   inCore ? coreApp : 0,
                RecencyCount:         inner.RecencyCount,
                CoOccurrenceJobCount: inner.CoOccurrenceJobCount,
                Reason:               reason);
        }

        // Cluster-core ingredients NOT in inner output → add them at rank 0.
        foreach (var (ing, appCount) in coreCounts)
        {
            if (byId.ContainsKey(ing)) continue;
            byId[ing] = new ClusterInformedPrewarmRecommendation(
                IngredientId:         ing,
                Score:                1.0,
                ClusterPriorityRank:  0,
                InSharedClusterCore:  true,
                DirectlyQueued:       directIngredients.Contains(ing),
                ClusterAppearances:   appCount,
                RecencyCount:         0,
                CoOccurrenceJobCount: 0,
                Reason:               $"Cluster-core (appears in {appCount} selected cluster(s)); no historical usage.");
        }

        // Direct-queued ingredients NOT in inner output and not in core → add at rank 1.
        // (Inner 5.3 caps at MaxRecommendations and may have dropped some.)
        foreach (var ing in directIngredients)
        {
            if (byId.ContainsKey(ing)) continue;
            byId[ing] = new ClusterInformedPrewarmRecommendation(
                IngredientId:         ing,
                Score:                1.0,
                ClusterPriorityRank:  1,
                InSharedClusterCore:  false,
                DirectlyQueued:       true,
                ClusterAppearances:   0,
                RecencyCount:         0,
                CoOccurrenceJobCount: 0,
                Reason:               "Selected-job direct (queued for today's render); no historical usage.");
        }

        // ── Step 5: rank + cap ─────────────────────────────────────────────────
        var ranked = byId.Values
            .OrderBy(r => r.ClusterPriorityRank)
            .ThenByDescending(r => r.Score)
            .ThenBy(r => r.IngredientId, StringComparer.Ordinal)
            .Take(p.MaxRecommendations)
            .ToList();

        var reasonOut =
            $"Considered {budgetPlan.JobsSelected} selected job(s) across "
            + $"{budgetPlan.ClustersSelected} atom(s); "
            + $"{coreCounts.Count} cluster-core ingredient(s), "
            + $"{directIngredients.Count} selected-job ingredient(s); "
            + $"emitted {ranked.Count} recommendation(s).";

        return new ClusterInformedPrewarmReport(
            InnerReport:                innerReport,
            ClusterCoreIngredientCount: coreCounts.Count,
            SelectedJobIngredientCount: directIngredients.Count,
            RecommendationCount:        ranked.Count,
            Recommendations:            ranked,
            Reason:                     reasonOut);
    }
}
