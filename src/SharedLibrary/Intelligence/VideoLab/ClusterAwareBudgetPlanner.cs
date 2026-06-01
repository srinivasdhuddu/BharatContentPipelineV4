// VL.cog.budget.cluster — Innovation 5.5d:
//   cluster-aware budget planner — SECOND FUSION (three-way composite)
//   over 5.5 (JobAffinityClusterer), 5.4e (BottleneckAwareBudgetPlanner)
//   and 5.2 (RenderBudgetPlanner).
//
// 5.4e padded individual job estimates with stage tail stats then ran a
// per-job knapsack. That's already a fusion (5.4 → 5.2) but it still
// treats the queue as a flat list of independent atoms. In reality,
// pending jobs that share most of their ingredient set (5.5 clusters)
// can be co-rendered back-to-back — the SECOND job in the cluster
// reuses the warm-cache hits the FIRST job paid for, so its EFFECTIVE
// wall-clock cost is lower than its standalone duration estimate.
//
// 5.5d closes the loop: knapsack-pack WHOLE CLUSTERS as atoms (whole
// cluster in or whole cluster out) using an amortisation discount that
// grows with the cluster's `SharedIngredients.Count`. Unclustered jobs
// participate as singleton clusters of 1 with zero discount. The
// pipeline is:
//
//   candidates ──► 5.5.Cluster ──► JobAffinityReport
//          │                                │
//          ├──► 5.4e pad logic ──► PadDecisions
//          │                                │
//          └────────────────────────────────┴──► cluster atoms ──►
//                       greedy knapsack ──► ClusterAwareBudgetPlan
//
// AMORTISATION FORMULA:
//
//   discount = min(MaxClusterDiscount, SharedIngredients × DiscountPerShared)
//   effective_cost = sum(padded) × (1 − discount)
//   cluster_priority = mean(priority_per_member)
//
// Defaults: DiscountPerShared=0.02 (2% off the cluster total per shared
// ingredient), MaxClusterDiscount=0.30 (cap at 30% off).
//
// At DiscountPerShared=0 the plan reduces to a per-cluster greedy that
// preserves cluster atomicity but does NO amortisation — the effective
// cost equals the padded total. This is the "atomicity-only identity"
// (locked by `Zero_discount_preserves_padded_costs`).
//
// Locked properties:
//
//   1. PURE — same candidates + report + policy → same plan.
//   2. ATOMIC — every cluster is fully selected or fully rejected; no
//      partial cluster selections leak into SelectedJobIds.
//   3. NEVER OVERRUNS — sum of selected effective costs ≤ BudgetMs.
//   4. UNCLUSTERED = SINGLETON — every unclustered job becomes a
//      cluster of size 1 with discount=0 and contributes individually.
//   5. DISCOUNT MONOTONIC — more SharedIngredients → ≥ discount,
//      bounded above by MaxClusterDiscount.
//   6. DISCOUNT=0 IDENTITY — at DiscountPerShared=0 the effective cost
//      equals the padded total for every cluster.
//   7. DETERMINISTIC TIE-BREAK — equal value-density clusters ordered
//      by ClusterId asc; final selected list ordered by ClusterId asc.
//   8. PASS-THROUGH transparency — the inner JobAffinityReport AND the
//      full per-job PadDecisions are both surfaced on the output plan.

using System;
using System.Collections.Generic;
using System.Linq;
using SharedLibrary.Enums;

namespace SharedLibrary.Intelligence.VideoLab;

/// <summary>One pending render carrying everything 5.5d needs to fuse all three primitives.</summary>
public sealed record ClusterAwareJobCandidate(
    Guid JobId,
    long BaseEstimatedDurationMs,
    double PriorityScore,
    string PrimaryStage,
    UserRenderIntent Intent,
    RenderMode Mode,
    IReadOnlySet<string> IngredientIds);

/// <summary>One bundle (cluster of ≥1 jobs) considered by the knapsack.</summary>
public sealed record ClusterSelection(
    int ClusterId,                          // -1 for synthetic singleton (unclustered job)
    IReadOnlyList<Guid> JobIds,
    int MemberCount,
    long SumBaseDurationMs,
    long SumPaddedDurationMs,
    long EffectiveCostMs,                   // padded × (1 − discount)
    long AmortisedSavingsMs,                // padded − effective
    double AppliedDiscount,                 // ∈ [0, MaxClusterDiscount]
    int SharedIngredientCount,
    double ClusterPriorityScore,            // mean of member priorities
    bool Selected,
    string Reason);

/// <summary>Tunable policy for 5.5d.</summary>
public sealed record ClusterAwareBudgetPolicy(
    /// <summary>Total render-time budget. Default 4 hours.</summary>
    long BudgetMs = 4L * 60L * 60L * 1000L,
    /// <summary>Pad coefficient α — same role as 5.4e. Default 0.5.</summary>
    double PadCoefficient = 0.5,
    /// <summary>Hard cap on the pad multiplier. Default 3.0.</summary>
    double MaxPadMultiplier = 3.0,
    /// <summary>Multiplier when a stage has no statistics. Default 1.0.</summary>
    double NoStatsFallbackMultiplier = 1.0,
    /// <summary>Discount per shared ingredient. Default 0.02 (2%).</summary>
    double DiscountPerSharedIngredient = 0.02,
    /// <summary>Cap on cluster discount. Default 0.30 (30%).</summary>
    double MaxClusterDiscount = 0.30,
    /// <summary>Minimum cluster size for 5.5. Default 2.</summary>
    int MinClusterSize = 2,
    /// <summary>Maximum cluster size for 5.5. Default 20.</summary>
    int MaxClusterSize = 20,
    /// <summary>Jaccard threshold for 5.5. Default 0.5.</summary>
    double JaccardThreshold = 0.5);

/// <summary>Final 5.5d plan — wraps both the affinity report and per-job pad decisions.</summary>
public sealed record ClusterAwareBudgetPlan(
    JobAffinityReport AffinityReport,
    IReadOnlyList<StagePadDecision> PadDecisions,
    IReadOnlyList<ClusterSelection> ClusterSelections,
    IReadOnlyList<Guid> SelectedJobIds,
    IReadOnlyList<int> SelectedClusterIds,
    int CandidatesConsidered,
    int JobsSelected,
    int ClustersSelected,
    long TotalEffectiveCostMs,
    long TotalAmortisedSavingsMs,
    long BudgetMs,
    long RemainingBudgetMs,
    double TotalClusterPriority,
    string Reason);

/// <summary>Pure three-way fusion: 5.5 clustering + 5.4e padding + atomic-cluster knapsack.</summary>
public static class ClusterAwareBudgetPlanner
{
    public static ClusterAwareBudgetPlan Plan(
        IEnumerable<ClusterAwareJobCandidate> candidates,
        BottleneckReport bottleneckReport,
        ClusterAwareBudgetPolicy? policy = null)
    {
        ArgumentNullException.ThrowIfNull(candidates);
        ArgumentNullException.ThrowIfNull(bottleneckReport);
        var p = policy ?? new ClusterAwareBudgetPolicy();

        if (p.BudgetMs <= 0)
            throw new ArgumentOutOfRangeException(nameof(policy), "BudgetMs must be > 0.");
        if (p.PadCoefficient < 0)
            throw new ArgumentOutOfRangeException(nameof(policy), "PadCoefficient must be ≥ 0.");
        if (p.MaxPadMultiplier < 1.0)
            throw new ArgumentOutOfRangeException(nameof(policy), "MaxPadMultiplier must be ≥ 1.0.");
        if (p.NoStatsFallbackMultiplier < 1.0)
            throw new ArgumentOutOfRangeException(nameof(policy), "NoStatsFallbackMultiplier must be ≥ 1.0.");
        if (p.NoStatsFallbackMultiplier > p.MaxPadMultiplier)
            throw new ArgumentOutOfRangeException(nameof(policy), "NoStatsFallbackMultiplier must be ≤ MaxPadMultiplier.");
        if (p.DiscountPerSharedIngredient < 0)
            throw new ArgumentOutOfRangeException(nameof(policy), "DiscountPerSharedIngredient must be ≥ 0.");
        if (p.MaxClusterDiscount < 0 || p.MaxClusterDiscount >= 1.0)
            throw new ArgumentOutOfRangeException(nameof(policy), "MaxClusterDiscount must be in [0, 1).");

        var candList = candidates.Where(c => c is not null).ToList();

        if (candList.Count == 0)
        {
            return new ClusterAwareBudgetPlan(
                AffinityReport:         JobAffinityReport.Empty("No candidates supplied."),
                PadDecisions:           Array.Empty<StagePadDecision>(),
                ClusterSelections:      Array.Empty<ClusterSelection>(),
                SelectedJobIds:         Array.Empty<Guid>(),
                SelectedClusterIds:     Array.Empty<int>(),
                CandidatesConsidered:   0,
                JobsSelected:           0,
                ClustersSelected:       0,
                TotalEffectiveCostMs:   0,
                TotalAmortisedSavingsMs:0,
                BudgetMs:               p.BudgetMs,
                RemainingBudgetMs:      p.BudgetMs,
                TotalClusterPriority:   0,
                Reason:                 "No candidates supplied.");
        }

        // ── Step 1: cluster the candidates via 5.5 ──────────────────────
        var affinityCands = candList.Select(c => new JobAffinityCandidate(
            JobId:         c.JobId,
            IngredientIds: c.IngredientIds ?? new HashSet<string>(),
            Intent:        c.Intent,
            Mode:          c.Mode));
        var affinity = JobAffinityClusterer.Cluster(affinityCands, new JobAffinityPolicy(
            MinClusterSize:   p.MinClusterSize,
            MaxClusterSize:   p.MaxClusterSize,
            JaccardThreshold: p.JaccardThreshold));

        // ── Step 2: per-job pad decisions (inline 5.4e formula) ─────────
        var padDecisions = new List<StagePadDecision>(candList.Count);
        var paddedById = new Dictionary<Guid, long>(candList.Count);
        foreach (var c in candList)
        {
            var stage = c.PrimaryStage ?? string.Empty;
            double multiplier;
            string reason;
            if (!string.IsNullOrWhiteSpace(stage)
                && bottleneckReport.Statistics.TryGetValue(stage, out var stats)
                && stats.MeanMs > 0)
            {
                var ratio    = stats.P95Ms / stats.MeanMs;
                var rawNudge = p.PadCoefficient * Math.Max(0, ratio - 1.0);
                var capped   = Math.Min(rawNudge, p.MaxPadMultiplier - 1.0);
                multiplier = 1.0 + Math.Max(0, capped);
                reason     = $"Stage '{stage}' P95/Mean={ratio:0.##} → multiplier {multiplier:0.###}.";
            }
            else
            {
                multiplier = p.NoStatsFallbackMultiplier;
                reason     = string.IsNullOrWhiteSpace(stage)
                    ? $"No PrimaryStage on job — fallback multiplier {multiplier:0.###}."
                    : $"Stage '{stage}' has no statistics in window — fallback multiplier {multiplier:0.###}.";
            }
            var paddedMs = Math.Max(c.BaseEstimatedDurationMs,
                (long)Math.Ceiling(c.BaseEstimatedDurationMs * multiplier));
            padDecisions.Add(new StagePadDecision(
                JobId:                     c.JobId,
                Stage:                     stage,
                BaseEstimatedDurationMs:   c.BaseEstimatedDurationMs,
                PaddedEstimatedDurationMs: paddedMs,
                AppliedMultiplier:         multiplier,
                Reason:                    reason));
            paddedById[c.JobId] = paddedMs;
        }

        var candById = candList.ToDictionary(c => c.JobId);

        // ── Step 3: build cluster atoms ─────────────────────────────────
        var atoms = new List<ClusterSelection>();
        var clusteredJobIds = new HashSet<Guid>();

        foreach (var cl in affinity.Clusters)
        {
            long sumBase = 0, sumPadded = 0;
            double sumPriority = 0;
            int validMembers = 0;
            var memberJobIds = new List<Guid>(cl.JobIds.Count);
            foreach (var jid in cl.JobIds)
            {
                if (!candById.TryGetValue(jid, out var c)) continue;
                clusteredJobIds.Add(jid);
                memberJobIds.Add(jid);
                sumBase     += Math.Max(0, c.BaseEstimatedDurationMs);
                sumPadded   += paddedById.TryGetValue(jid, out var pd) ? pd : 0;
                sumPriority += c.PriorityScore;
                validMembers++;
            }
            if (validMembers == 0) continue;
            var sharedCount = cl.SharedIngredients.Count;
            var rawDiscount = sharedCount * p.DiscountPerSharedIngredient;
            var discount    = Math.Min(p.MaxClusterDiscount, Math.Max(0, rawDiscount));
            var effective   = (long)Math.Ceiling(sumPadded * (1.0 - discount));
            // Floor effective at 1ms so a fully-discounted cluster still consumes a slot;
            // never let it exceed sumPadded (defensive — discount is non-negative).
            if (effective > sumPadded) effective = sumPadded;
            if (effective < 0)         effective = 0;
            var savings = sumPadded - effective;
            atoms.Add(new ClusterSelection(
                ClusterId:               cl.ClusterId,
                JobIds:                  memberJobIds,
                MemberCount:             validMembers,
                SumBaseDurationMs:       sumBase,
                SumPaddedDurationMs:     sumPadded,
                EffectiveCostMs:         effective,
                AmortisedSavingsMs:      savings,
                AppliedDiscount:         discount,
                SharedIngredientCount:   sharedCount,
                ClusterPriorityScore:    sumPriority / validMembers,
                Selected:                false,
                Reason:                  $"Cluster {cl.ClusterId}: {validMembers} jobs, "
                                       + $"{sharedCount} shared → {discount * 100:0.#}% discount, "
                                       + $"effective {effective}ms (saved {savings}ms)."));
        }

        // Synthetic singleton atoms for every unclustered job
        // (negative ClusterId namespace so they never collide with real cluster IDs).
        int syntheticId = -1;
        foreach (var c in candList)
        {
            if (clusteredJobIds.Contains(c.JobId)) continue;
            if (!paddedById.TryGetValue(c.JobId, out var pd)) continue;
            atoms.Add(new ClusterSelection(
                ClusterId:               syntheticId,
                JobIds:                  new[] { c.JobId },
                MemberCount:             1,
                SumBaseDurationMs:       Math.Max(0, c.BaseEstimatedDurationMs),
                SumPaddedDurationMs:     pd,
                EffectiveCostMs:         pd,
                AmortisedSavingsMs:      0,
                AppliedDiscount:         0.0,
                SharedIngredientCount:   0,
                ClusterPriorityScore:    c.PriorityScore,
                Selected:                false,
                Reason:                  $"Singleton {c.JobId} (unclustered): effective {pd}ms."));
            syntheticId--;
        }

        // ── Step 4: greedy atomic-cluster knapsack ──────────────────────
        // Sort by value-density desc (priority / cost), tie-break by ClusterId asc.
        // Only consider atoms whose effective cost fits the budget on its own.
        var ranked = atoms
            .Where(a => a.EffectiveCostMs > 0 && a.EffectiveCostMs <= p.BudgetMs && a.ClusterPriorityScore > 0)
            .OrderByDescending(a => a.ClusterPriorityScore / Math.Max(1.0, a.EffectiveCostMs))
            .ThenBy(a => a.ClusterId)
            .ToList();

        var selected = new List<ClusterSelection>();
        long remaining = p.BudgetMs;
        foreach (var a in ranked)
        {
            if (a.EffectiveCostMs > remaining) continue;
            selected.Add(a with { Selected = true });
            remaining -= a.EffectiveCostMs;
        }

        // Build final selection list: selected (with Selected=true) + non-selected (Selected=false),
        // ordered by ClusterId asc (negative singletons come first; clusters by id asc).
        var selectedKeys = selected.Select(s => s.ClusterId).ToHashSet();
        var finalList = atoms
            .Select(a => selectedKeys.Contains(a.ClusterId) ? a with { Selected = true } : a)
            .OrderBy(a => a.ClusterId)
            .ToList();

        var selectedJobIds = selected
            .SelectMany(s => s.JobIds)
            .OrderBy(g => g)
            .ToList();
        var selectedClusterIds = selected
            .Select(s => s.ClusterId)
            .OrderBy(id => id)
            .ToList();

        long totalEffective = selected.Sum(s => s.EffectiveCostMs);
        long totalSavings   = selected.Sum(s => s.AmortisedSavingsMs);
        double totalPriority = selected.Sum(s => s.ClusterPriorityScore);

        var reasonOut =
            $"Considered {candList.Count} job(s) in {atoms.Count} atom(s) "
            + $"({affinity.ClusterCount} clusters + {atoms.Count - affinity.ClusterCount} singletons); "
            + $"selected {selected.Count} atom(s) covering {selectedJobIds.Count} job(s); "
            + $"effective {totalEffective}ms / budget {p.BudgetMs}ms; "
            + $"amortised {totalSavings}ms via cluster discounts.";

        return new ClusterAwareBudgetPlan(
            AffinityReport:         affinity,
            PadDecisions:           padDecisions,
            ClusterSelections:      finalList,
            SelectedJobIds:         selectedJobIds,
            SelectedClusterIds:     selectedClusterIds,
            CandidatesConsidered:   candList.Count,
            JobsSelected:           selectedJobIds.Count,
            ClustersSelected:       selected.Count,
            TotalEffectiveCostMs:   totalEffective,
            TotalAmortisedSavingsMs:totalSavings,
            BudgetMs:               p.BudgetMs,
            RemainingBudgetMs:      remaining,
            TotalClusterPriority:   totalPriority,
            Reason:                 reasonOut);
    }
}
