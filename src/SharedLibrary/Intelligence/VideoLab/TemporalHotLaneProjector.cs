// VL.cog.gate.temporal — Innovation 5.7c6d:
//   temporal hot-lane projector — EIGHTH FUSION over
//   5.7c6 (gate-aware cluster priority) × per-job publish deadlines.
//
// 5.7c6 already lifts FullyAutoApproved clusters above mixed/manual ones via
// `GateBoostedPriority`. But two FullyAutoApproved clusters with identical
// gate-boosted priority can still differ wildly in WHEN they need to publish:
// a cluster with a 2-hour publish deadline must dispatch BEFORE a cluster
// with an 18-hour deadline, even if both are equally gate-clean.
//
// 5.7c6d projects per-job publish deadlines onto 5.7c6's rankings and adds
// a temporal urgency boost ON TOP OF the gate boost — but ONLY for clusters
// that 5.7c6 already classified as FullyAutoApproved. Why? Because manual-
// review clusters are gated downstream by the operator review queue; bumping
// their RENDER priority based on deadline urgency doesn't make them publish
// faster — they'll still wait for the operator. The temporal boost is
// strictly additive on the FAST LANE (already-cleared) clusters, which
// matches §K's rule of compounding existing surfaces.
//
// Per cluster:
//   1. Look up cluster's JobIds via ClusterSelection (matches 5.7c6's input).
//   2. Earliest deadline = min(deadlines[jobId]) across cluster members that
//      have a deadline entry. Jobs absent from the deadline map contribute
//      no urgency; if NO members have deadlines, the cluster gets zero
//      temporal boost (conservative-by-default — same posture as 5.7c6's
//      treatment of missing AutoApprovalDecisions).
//   3. HoursToDeadline = max(0, (earliest − nowUtc).TotalHours). Past-due
//      deadlines saturate at zero (maximum urgency).
//   4. UrgencyFraction = clamp(1 − HoursToDeadline / UrgencyWindow.TotalHours,
//      0, 1). A cluster outside the urgency window contributes 0 boost.
//   5. AppliedTemporalBoost = (FullyAutoApproved ? DeadlineUrgencyBoost ×
//      UrgencyFraction : 0).
//   6. TemporalBoostedPriority = GateBoostedPriority × (1 + AppliedTemporalBoost).
//
// Sort: TemporalBoostedPriority desc, then ClusterId asc.
// HotLaneClusterIds: clusters with AppliedTemporalBoost > 0 AND
// WasSelectedByBudget — i.e. fast-lane clusters that ALSO earned a temporal
// kicker AND are scheduled to render today.
//
// Locked properties:
//
//   1. PURE — same gateReport + plan + deadlines + nowUtc + policy → same report.
//   2. NO BOOST FOR NON-FULLY-APPROVED — manual-review and mixed clusters
//      keep their GateBoostedPriority; no temporal kicker can sneak past
//      the gate.
//   3. NO BOOST WITHOUT DEADLINE DATA — clusters whose members lack
//      deadline entries get zero temporal boost (conservative).
//   4. URGENCY CLAMPED [0,1] — past-due saturates at 1, far-future at 0.
//   5. EARLIEST WINS — within a cluster, the soonest member deadline drives
//      urgency (the cluster can't publish until ALL members are ready, but
//      the OPERATOR-VISIBLE deadline is the earliest one).
//   6. POLICY VALIDATION — DeadlineUrgencyBoost ∈ [0..5], UrgencyWindow > 0.
//   7. DETERMINISTIC ordering by (TemporalBoostedPriority desc, ClusterId asc).
//   8. RANK COVERAGE — every ranking row from 5.7c6 surfaces here (no row
//      is dropped); a row may simply have AppliedTemporalBoost=0.

using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

/// <summary>One temporal hot-lane row, one per cluster from the source 5.7c6 report.</summary>
public sealed record TemporalHotLaneRanking(
    int ClusterId,
    int MemberCount,
    bool FullyAutoApproved,
    bool WasSelectedByBudget,
    DateTimeOffset? EarliestDeadlineUtc,
    int MembersWithDeadline,
    double HoursToDeadline,
    double UrgencyFraction,
    double GateBoostedPriority,
    double TemporalBoostedPriority,
    double AppliedTemporalBoost,
    string Reason);

/// <summary>Tunable temporal-urgency knobs for 5.7c6d.</summary>
public sealed record TemporalHotLanePolicy(
    double DeadlineUrgencyBoost = 0.30,
    TimeSpan? UrgencyWindow = null)
{
    public static TemporalHotLanePolicy Default { get; } = new();

    public double DeadlineUrgencyBoost { get; init; } = DeadlineUrgencyBoost is >= 0 and <= 5
        ? DeadlineUrgencyBoost
        : throw new ArgumentOutOfRangeException(nameof(DeadlineUrgencyBoost));

    public TimeSpan? UrgencyWindow { get; init; } = ValidateWindow(UrgencyWindow);

    private static TimeSpan? ValidateWindow(TimeSpan? window)
    {
        if (window is null) return null;
        if (window.Value <= TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(UrgencyWindow));
        return window;
    }
}

/// <summary>Final projection envelope for 5.7c6d.</summary>
public sealed record TemporalHotLaneReport(
    IReadOnlyList<TemporalHotLaneRanking> Rankings,
    IReadOnlyList<int> HotLaneClusterIds,
    int TotalClustersAnalysed,
    int EligibleForBoostCount,
    int BoostedCount,
    string Reason,
    TemporalHotLanePolicy AppliedPolicy);

/// <summary>Pure projection over 5.7c6 + per-job deadlines. EIGHTH FUSION.</summary>
public static class TemporalHotLaneProjector
{
    private const string Ns = "VL.cog.gate.temporal";

    public static TemporalHotLaneReport Project(
        GateAwareClusterPriorityReport gateReport,
        ClusterAwareBudgetPlan plan,
        IReadOnlyDictionary<Guid, DateTimeOffset>? deadlines,
        DateTimeOffset nowUtc,
        TemporalHotLanePolicy? policy = null)
    {
        if (gateReport is null) throw new ArgumentNullException(nameof(gateReport));
        if (plan is null) throw new ArgumentNullException(nameof(plan));
        policy ??= TemporalHotLanePolicy.Default;

        var window = policy.UrgencyWindow ?? TimeSpan.FromHours(24);
        var windowHours = window.TotalHours;

        // Index plan's clusters by ClusterId for fast JobIds lookup.
        var clustersById = plan.ClusterSelections.ToDictionary(c => c.ClusterId);

        var rows = new List<TemporalHotLaneRanking>(gateReport.Rankings.Count);
        var eligibleCount = 0;
        var boostedCount = 0;

        foreach (var src in gateReport.Rankings)
        {
            DateTimeOffset? earliest = null;
            var membersWithDeadline = 0;

            if (deadlines is not null && deadlines.Count > 0
                && clustersById.TryGetValue(src.ClusterId, out var clusterSel))
            {
                foreach (var jobId in clusterSel.JobIds)
                {
                    if (deadlines.TryGetValue(jobId, out var dl))
                    {
                        membersWithDeadline++;
                        if (earliest is null || dl < earliest.Value) earliest = dl;
                    }
                }
            }

            double hoursToDeadline = 0;
            double urgency = 0;
            if (earliest is not null)
            {
                var raw = (earliest.Value - nowUtc).TotalHours;
                hoursToDeadline = raw < 0 ? 0 : raw;
                urgency = 1 - hoursToDeadline / windowHours;
                if (urgency < 0) urgency = 0;
                else if (urgency > 1) urgency = 1;
            }

            if (src.FullyAutoApproved) eligibleCount++;

            double appliedBoost = 0;
            if (src.FullyAutoApproved && urgency > 0)
            {
                appliedBoost = policy.DeadlineUrgencyBoost * urgency;
                if (appliedBoost > 0) boostedCount++;
            }

            var temporalBoosted = src.GateBoostedPriority * (1 + appliedBoost);

            string reason;
            if (!src.FullyAutoApproved)
                reason = $"{Ns}: cluster={src.ClusterId} not-fully-approved → no temporal boost";
            else if (membersWithDeadline == 0)
                reason = $"{Ns}: cluster={src.ClusterId} no-deadline-data → no temporal boost";
            else if (appliedBoost == 0)
                reason = $"{Ns}: cluster={src.ClusterId} outside-urgency-window (h={hoursToDeadline:F2}/{windowHours:F2})";
            else
                reason = $"{Ns}: cluster={src.ClusterId} urgency={urgency:F4} × boost={policy.DeadlineUrgencyBoost:F4} → +{appliedBoost:F4}";

            rows.Add(new TemporalHotLaneRanking(
                ClusterId: src.ClusterId,
                MemberCount: src.MemberCount,
                FullyAutoApproved: src.FullyAutoApproved,
                WasSelectedByBudget: src.WasSelectedByBudget,
                EarliestDeadlineUtc: earliest,
                MembersWithDeadline: membersWithDeadline,
                HoursToDeadline: hoursToDeadline,
                UrgencyFraction: urgency,
                GateBoostedPriority: src.GateBoostedPriority,
                TemporalBoostedPriority: temporalBoosted,
                AppliedTemporalBoost: appliedBoost,
                Reason: reason));
        }

        rows.Sort((a, b) =>
        {
            var c = b.TemporalBoostedPriority.CompareTo(a.TemporalBoostedPriority);
            return c != 0 ? c : a.ClusterId.CompareTo(b.ClusterId);
        });

        var hotLane = rows
            .Where(r => r.AppliedTemporalBoost > 0 && r.WasSelectedByBudget)
            .Select(r => r.ClusterId)
            .ToList();

        var totalReason = rows.Count == 0
            ? $"{Ns}: empty gate report → no rankings"
            : $"{Ns}: clusters={rows.Count} eligible(fully-auto)={eligibleCount} boosted={boostedCount} hot-lane={hotLane.Count}";

        return new TemporalHotLaneReport(
            Rankings: rows,
            HotLaneClusterIds: hotLane,
            TotalClustersAnalysed: rows.Count,
            EligibleForBoostCount: eligibleCount,
            BoostedCount: boostedCount,
            Reason: totalReason,
            AppliedPolicy: policy);
    }
}
