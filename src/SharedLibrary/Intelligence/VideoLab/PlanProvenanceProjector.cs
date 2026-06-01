// ============================================================================
// PlanProvenanceProjector — Innovation 5.8b
// ============================================================================
// TWELFTH FUSION. The PROVENANCE AXIS — for every selected job, emit the chain
// of cognitive primitives that touched it, with each primitive's verdict and a
// human-readable detail string. Per-job DECISION DNA.
//
// Why this matters: when an operator asks "why is job X being rendered now?",
// today the answer requires reading four reports side-by-side. 5.8b collapses
// that into a single ProvenanceRecord:
//
//   J(7) →  5.5     clustered into 1 (3 members)
//          5.4e    padded +45ms
//          5.5d    budget-selected (atomic-bundle 1, eff=58000ms)
//          5.7c6   fast-laned (boost=+0.50, coverage=1.00)
//          5.7c6d  hot-laned (urgency=1.00, hours=−1)
//          5.7c6e  cache-prewarmed-top-K (cluster shares {a,b,c} → 3 in top-K)
//
// Every numeric in the IDE Explain Drawer can now point at one ProvenanceStamp.
// One-click falsifiability for any rendering decision.
//
// Pure projection over the full stack. No I/O, no clock — all time-sensitive
// inputs already projected via 5.7c6d.
//
// Discipline:
//   §I-2 — pure projection.
//   §I-3 — math fully visible; NO clock anywhere.
//   §K rule #5 — additive, ≤700 prod LOC.
// ============================================================================

using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

/// <summary>One stamp in a job's provenance chain.</summary>
public sealed record ProvenanceStamp(
    string PrimitiveId,        // e.g. "5.7c6"
    string PrimitiveName,      // short verb, e.g. "fast-laned"
    string Verdict,            // one-word outcome, e.g. "selected", "fast-laned", "rejected"
    string Detail);            // human-readable specifics

/// <summary>One job's full provenance chain.</summary>
public sealed record JobProvenance(
    Guid JobId,
    int ClusterId,             // -1 if singleton
    bool WasSelected,
    bool WasFastLaned,
    bool WasHotLaned,
    int CachePrewarmTopKHits,  // count of cluster shared ingredients in top-K of 5.7c6e
    IReadOnlyList<ProvenanceStamp> Stamps);

/// <summary>Tunable knobs for 5.8b.</summary>
public sealed record PlanProvenancePolicy(
    int CachePrewarmTopK = 10,
    bool IncludeRejectedJobs = false)
{
    public static PlanProvenancePolicy Default { get; } = new();

    public int CachePrewarmTopK { get; init; } = CachePrewarmTopK >= 1
        ? CachePrewarmTopK
        : throw new ArgumentOutOfRangeException(nameof(CachePrewarmTopK));
}

/// <summary>Final envelope.</summary>
public sealed record PlanProvenanceReport(
    IReadOnlyList<JobProvenance> JobProvenances,
    int JobsWithProvenance,
    int TotalStampsEmitted,
    int DistinctPrimitivesObserved,
    string Reason,
    PlanProvenancePolicy AppliedPolicy);

/// <summary>Pure projection. TWELFTH FUSION — opens the provenance axis.</summary>
public static class PlanProvenanceProjector
{
    private const string Ns = "VL.cog.provenance";

    public static PlanProvenanceReport Project(
        ClusterAwareBudgetPlan plan,
        GateAwareClusterPriorityReport gateReport,
        TemporalHotLaneReport hotLaneReport,
        GateAwarePrewarmReport prewarmReport,
        PlanProvenancePolicy? policy = null)
    {
        if (plan is null) throw new ArgumentNullException(nameof(plan));
        if (gateReport is null) throw new ArgumentNullException(nameof(gateReport));
        if (hotLaneReport is null) throw new ArgumentNullException(nameof(hotLaneReport));
        if (prewarmReport is null) throw new ArgumentNullException(nameof(prewarmReport));
        policy ??= PlanProvenancePolicy.Default;

        // Indexes ───────────────────────────────────────────────────────────
        var clusterById = plan.ClusterSelections.ToDictionary(c => c.ClusterId);
        var jobToClusterId = new Dictionary<Guid, int>();
        foreach (var sel in plan.ClusterSelections)
            foreach (var jid in sel.JobIds ?? Array.Empty<Guid>())
                jobToClusterId[jid] = sel.ClusterId;

        var affinityClusterById = (plan.AffinityReport?.Clusters
                ?? (IReadOnlyList<JobAffinityCluster>)Array.Empty<JobAffinityCluster>())
            .ToDictionary(c => c.ClusterId);

        var gateRankingByCluster = (gateReport.Rankings
                ?? (IReadOnlyList<GateAwareClusterRanking>)Array.Empty<GateAwareClusterRanking>())
            .ToDictionary(r => r.ClusterId);

        var hotLaneRankingByCluster = (hotLaneReport.Rankings
                ?? (IReadOnlyList<TemporalHotLaneRanking>)Array.Empty<TemporalHotLaneRanking>())
            .ToDictionary(r => r.ClusterId);

        var fastLaneSet = gateReport.FastLaneClusterIds?.ToHashSet() ?? new HashSet<int>();
        var hotLaneSet = hotLaneReport.HotLaneClusterIds?.ToHashSet() ?? new HashSet<int>();
        var selectedSet = plan.SelectedJobIds?.ToHashSet() ?? new HashSet<Guid>();

        var topKIngredients = (prewarmReport.Recommendations
                ?? (IReadOnlyList<GateAwarePrewarmRecommendation>)Array.Empty<GateAwarePrewarmRecommendation>())
            .Take(policy.CachePrewarmTopK)
            .Select(r => r.IngredientId)
            .ToHashSet(StringComparer.Ordinal);

        // Pad-decision lookup (5.4e stamp)
        var padByJob = (plan.PadDecisions ?? (IReadOnlyList<StagePadDecision>)Array.Empty<StagePadDecision>())
            .GroupBy(p => p.JobId)
            .ToDictionary(g => g.Key, g => g.Sum(p => p.PaddedEstimatedDurationMs - p.BaseEstimatedDurationMs));

        // Iterate jobs ──────────────────────────────────────────────────────
        var allJobIds = jobToClusterId.Keys
            .Where(id => policy.IncludeRejectedJobs || selectedSet.Contains(id))
            .OrderBy(id => id)
            .ToList();

        var provenances = new List<JobProvenance>(capacity: allJobIds.Count);
        var distinctPrimitives = new HashSet<string>(StringComparer.Ordinal);
        var totalStamps = 0;

        foreach (var jobId in allJobIds)
        {
            var clusterId = jobToClusterId[jobId];
            var stamps = new List<ProvenanceStamp>(capacity: 6);

            // 5.5 affinity clusterer ────────────────────────────────────────
            if (clusterId >= 0 && affinityClusterById.TryGetValue(clusterId, out var aff))
            {
                stamps.Add(new ProvenanceStamp(
                    PrimitiveId:   "5.5",
                    PrimitiveName: "clusterer",
                    Verdict:       "clustered",
                    Detail:        $"into cluster {clusterId} (members={aff.MemberCount}, shared={aff.SharedIngredients?.Count ?? 0})"));
            }
            else
            {
                stamps.Add(new ProvenanceStamp(
                    PrimitiveId:   "5.5",
                    PrimitiveName: "clusterer",
                    Verdict:       "singleton",
                    Detail:        "no qualifying neighbours"));
            }

            // 5.4e tail-pad ─────────────────────────────────────────────────
            if (padByJob.TryGetValue(jobId, out var padDelta) && padDelta != 0)
            {
                stamps.Add(new ProvenanceStamp(
                    PrimitiveId:   "5.4e",
                    PrimitiveName: "tail-pad",
                    Verdict:       "padded",
                    Detail:        $"+{padDelta}ms across stages"));
            }

            // 5.5d budget knapsack ──────────────────────────────────────────
            if (clusterById.TryGetValue(clusterId, out var sel))
            {
                var verdict = selectedSet.Contains(jobId) ? "selected" : "rejected";
                stamps.Add(new ProvenanceStamp(
                    PrimitiveId:   "5.5d",
                    PrimitiveName: "budget-knapsack",
                    Verdict:       verdict,
                    Detail:        $"bundle={clusterId} eff={sel.EffectiveCostMs}ms saved={sel.AmortisedSavingsMs}ms discount={sel.AppliedDiscount:F3}"));
            }

            // 5.7c6 gate-aware priority ─────────────────────────────────────
            if (gateRankingByCluster.TryGetValue(clusterId, out var gateRow))
            {
                var verdict = fastLaneSet.Contains(clusterId) ? "fast-laned"
                            : gateReport.ReviewBlockedClusterIds?.Contains(clusterId) == true ? "review-blocked"
                            : "neutral";
                stamps.Add(new ProvenanceStamp(
                    PrimitiveId:   "5.7c6",
                    PrimitiveName: "gate-priority",
                    Verdict:       verdict,
                    Detail:        $"boost=+{gateRow.AppliedBoost:F3} coverage={gateRow.AutoApprovalCoverage:F2}"));
            }

            // 5.7c6d temporal hot-lane ──────────────────────────────────────
            if (hotLaneRankingByCluster.TryGetValue(clusterId, out var hotRow))
            {
                var wasHot = hotLaneSet.Contains(clusterId);
                stamps.Add(new ProvenanceStamp(
                    PrimitiveId:   "5.7c6d",
                    PrimitiveName: "temporal-hot-lane",
                    Verdict:       wasHot ? "hot-laned" : "not-hot",
                    Detail:        $"urgency={hotRow.UrgencyFraction:F3} boost=+{hotRow.AppliedTemporalBoost:F3}"));
            }

            // 5.7c6e gate-aware cache prewarm ───────────────────────────────
            // Count this job's cluster's shared ingredients that show up in top-K of 5.7c6e.
            var topKHits = 0;
            if (clusterId >= 0 && affinityClusterById.TryGetValue(clusterId, out var affForCache))
            {
                var shared = affForCache.SharedIngredients;
                if (shared is not null && shared.Count > 0)
                {
                    foreach (var s in shared)
                        if (topKIngredients.Contains(s)) topKHits++;
                }
            }
            stamps.Add(new ProvenanceStamp(
                PrimitiveId:   "5.7c6e",
                PrimitiveName: "cache-prewarm",
                Verdict:       topKHits > 0 ? "cache-prewarmed" : "cache-cold",
                Detail:        $"shared-ingredients-in-top-{policy.CachePrewarmTopK}={topKHits}"));

            foreach (var stamp in stamps)
            {
                distinctPrimitives.Add(stamp.PrimitiveId);
                totalStamps++;
            }

            provenances.Add(new JobProvenance(
                JobId:                 jobId,
                ClusterId:             clusterId,
                WasSelected:           selectedSet.Contains(jobId),
                WasFastLaned:          fastLaneSet.Contains(clusterId),
                WasHotLaned:           hotLaneSet.Contains(clusterId),
                CachePrewarmTopKHits:  topKHits,
                Stamps:                stamps));
        }

        var reason = $"{Ns}: jobs={provenances.Count} stamps={totalStamps} distinct-primitives={distinctPrimitives.Count}";

        return new PlanProvenanceReport(
            JobProvenances:           provenances,
            JobsWithProvenance:       provenances.Count,
            TotalStampsEmitted:       totalStamps,
            DistinctPrimitivesObserved: distinctPrimitives.Count,
            Reason:                   reason,
            AppliedPolicy:            policy);
    }
}
