using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

/// <summary>
/// Innovation 5.7c6 — Gate-Aware Cluster Priority Projector (★ BENCHMARK · 7TH FUSION).
///
/// Compounds 5.7c <see cref="ConfidenceGatedAutoApprovalEvaluator"/> with 5.5d
/// <see cref="ClusterAwareBudgetPlanner"/>. Given an already-built cluster-aware
/// budget plan AND a map of per-job auto-approval decisions, projects a
/// gate-aware re-ranking of clusters: bundles whose members ALL auto-approve get a
/// priority boost (they publish on a tighter timeline so the rendering tier should
/// dispatch them first); bundles with mixed gate verdicts get a proportional boost
/// based on coverage; bundles with any ManualReview are flagged "review-blocked"
/// because the operator review queue gates final publish regardless of render
/// completion.
///
/// CRUCIALLY this is a PURE PROJECTION — it does NOT re-execute the knapsack.
/// 5.5d's selection is the source of truth for "what runs today"; 5.7c6 only emits
/// HINTS for dispatch ordering and operator-dashboard priority badges.
///
/// Pure SharedLibrary; no I/O, no DI, no DB, deterministic.
/// </summary>
public static class GateAwareClusterPriorityProjector
{
    /// <summary>Project gate-aware priorities over a 5.5d plan + per-job gate decisions.</summary>
    /// <param name="plan">A pre-built cluster-aware budget plan from 5.5d.</param>
    /// <param name="decisions">Per-job auto-approval verdicts. Jobs absent from the map
    /// are treated as <see cref="AutoApprovalDecision.ManualReview"/>-equivalent (Unknown)
    /// so the projection is conservative — missing data never accidentally fast-lanes.</param>
    /// <param name="policy">Tunable boost coefficients.</param>
    public static GateAwareClusterPriorityReport Project(
        ClusterAwareBudgetPlan plan,
        IReadOnlyDictionary<Guid, AutoApprovalDecision>? decisions,
        GateAwareClusterPriorityPolicy? policy = null)
    {
        ArgumentNullException.ThrowIfNull(plan);
        policy ??= GateAwareClusterPriorityPolicy.Default;
        var safeDecisions = decisions ?? new Dictionary<Guid, AutoApprovalDecision>();

        var rankings = new List<GateAwareClusterRanking>(plan.ClusterSelections.Count);
        int fullyAuto = 0, fullyManual = 0, mixed = 0;

        foreach (var sel in plan.ClusterSelections)
        {
            int approve = 0, review = 0, unknown = 0;
            foreach (var jobId in sel.JobIds)
            {
                if (!safeDecisions.TryGetValue(jobId, out var d))
                {
                    unknown++;
                    continue;
                }
                if (d == AutoApprovalDecision.AutoApprove) approve++;
                else review++;
            }

            int total = sel.MemberCount;
            double coverage = total > 0 ? (double)approve / total : 0.0;
            bool fullyAutoApproved = total > 0 && approve == total;
            bool anyManual = review > 0;

            double boost;
            string boostReason;
            if (fullyAutoApproved)
            {
                boost = policy.FullyApprovedBoost;
                boostReason = $"all {total} members auto-approve; full boost {boost:F2}";
                fullyAuto++;
            }
            else if (review == total && total > 0)
            {
                boost = 0.0;
                boostReason = $"all {total} members manual-review; no boost";
                fullyManual++;
            }
            else
            {
                // Partial boost scales with coverage, never exceeding FullyApprovedBoost.
                boost = Math.Min(
                    policy.FullyApprovedBoost,
                    policy.PartialBoostPerCoverage * coverage);
                boostReason = $"coverage={coverage:F2}; partial boost {boost:F2}";
                if (approve > 0 || review > 0) mixed++;
                // (a fully-unknown cluster doesn't increment any of the three counters)
            }

            double original = sel.ClusterPriorityScore;
            double boosted = original * (1.0 + boost);

            rankings.Add(new GateAwareClusterRanking(
                ClusterId: sel.ClusterId,
                MemberCount: total,
                AutoApproveCount: approve,
                ManualReviewCount: review,
                UnknownCount: unknown,
                FullyAutoApproved: fullyAutoApproved,
                AnyManualReview: anyManual,
                AutoApprovalCoverage: coverage,
                OriginalPriority: original,
                GateBoostedPriority: boosted,
                AppliedBoost: boost,
                EffectiveCostMs: sel.EffectiveCostMs,
                WasSelectedByBudget: sel.Selected,
                Reason: boostReason));
        }

        // Deterministic ordering: GateBoostedPriority desc, ties → ClusterId asc.
        var ordered = rankings
            .OrderByDescending(r => r.GateBoostedPriority)
            .ThenBy(r => r.ClusterId)
            .ToArray();

        var fastLane = ordered
            .Where(r => r.FullyAutoApproved && r.WasSelectedByBudget)
            .Select(r => r.ClusterId)
            .ToArray();

        var reviewBlocked = ordered
            .Where(r => r.AnyManualReview && r.WasSelectedByBudget)
            .Select(r => r.ClusterId)
            .ToArray();

        string reason = ordered.Length == 0
            ? "no clusters in plan"
            : $"projected {ordered.Length} cluster(s); {fastLane.Length} fast-lane, {reviewBlocked.Length} review-blocked";

        return new GateAwareClusterPriorityReport(
            Rankings: ordered,
            FastLaneClusterIds: fastLane,
            ReviewBlockedClusterIds: reviewBlocked,
            TotalClustersAnalysed: ordered.Length,
            FullyAutoApprovedCount: fullyAuto,
            FullyManualReviewCount: fullyManual,
            MixedCount: mixed,
            Reason: reason,
            AppliedPolicy: policy);
    }
}

/// <summary>One cluster's gate-aware ranking row (per cluster in the source plan).</summary>
public sealed record GateAwareClusterRanking(
    int ClusterId,
    int MemberCount,
    int AutoApproveCount,
    int ManualReviewCount,
    int UnknownCount,
    bool FullyAutoApproved,
    bool AnyManualReview,
    double AutoApprovalCoverage,
    double OriginalPriority,
    double GateBoostedPriority,
    double AppliedBoost,
    long EffectiveCostMs,
    bool WasSelectedByBudget,
    string Reason);

/// <summary>Tunable boost knobs for 5.7c6.</summary>
public sealed record GateAwareClusterPriorityPolicy(
    double FullyApprovedBoost = 0.50,
    double PartialBoostPerCoverage = 0.20)
{
    public static GateAwareClusterPriorityPolicy Default { get; } = new();

    public double FullyApprovedBoost { get; init; } = FullyApprovedBoost is >= 0 and <= 5
        ? FullyApprovedBoost
        : throw new ArgumentOutOfRangeException(nameof(FullyApprovedBoost));

    public double PartialBoostPerCoverage { get; init; } = PartialBoostPerCoverage is >= 0 and <= 5
        ? PartialBoostPerCoverage
        : throw new ArgumentOutOfRangeException(nameof(PartialBoostPerCoverage));
}

/// <summary>Final projection envelope.</summary>
public sealed record GateAwareClusterPriorityReport(
    IReadOnlyList<GateAwareClusterRanking> Rankings,
    IReadOnlyList<int> FastLaneClusterIds,
    IReadOnlyList<int> ReviewBlockedClusterIds,
    int TotalClustersAnalysed,
    int FullyAutoApprovedCount,
    int FullyManualReviewCount,
    int MixedCount,
    string Reason,
    GateAwareClusterPriorityPolicy AppliedPolicy);
