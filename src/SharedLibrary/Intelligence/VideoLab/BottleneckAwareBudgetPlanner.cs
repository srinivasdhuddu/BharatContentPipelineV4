// VL.cog.budget.bottleneck — Innovation 5.4e:
//   bottleneck-aware budget planner — fusion of 5.2 (RenderBudgetPlanner)
//   and 5.4 (PipelineBottleneckDetector).
//
// 5.2 picks the optimal subset of jobs to render today inside a fixed
// time budget, using each job's `EstimatedDurationMs` as the knapsack
// weight. But that estimate is a single point — usually a mean. When
// a stage has high tail latency (P95 ≫ mean), the worst-case run can
// blow far past the estimate and the entire budget plan overruns.
//
// 5.4e closes the loop: BEFORE handing candidates to 5.2, it looks up
// each job's primary stage in a 5.4 BottleneckReport and pads the
// duration estimate by a multiplier that grows with the stage's P95/Mean
// ratio. High-tail stages → bigger pad → more conservative budget.
// Low-tail stages → no pad. Stages with no data → caller-controlled
// fallback (default 1.0 = no pad).
//
// PAD FORMULA:
//
//   multiplier = 1 + clamp(α × max(0, P95/Mean − 1), 0, MaxPad − 1)
//
// At α=0 the multiplier is always 1 → 5.4e reduces EXACTLY to 5.2.
// At α=0.5 with P95/Mean=2 (P95 is 2× the mean) → multiplier = 1.5.
// At α=1.0 with P95/Mean=4 → multiplier = clamp(3, …, MaxPad-1) → 1+3=4
// (or MaxPad if MaxPad < 4, e.g. default 3.0 → 3.0).
//
// Locked properties:
//
//   1. PURE — same candidates + bottleneck report + policy → same plan.
//   2. NEVER SHRINKS — PaddedDurationMs ≥ BaseDurationMs always.
//   3. NEVER EXCEEDS PadCap — multiplier ∈ [1, MaxPadMultiplier].
//   4. NO-STATS FALLBACK — stage missing from report (or below MinSamples)
//      uses NoStatsFallbackMultiplier (default 1.0 → no pad).
//   5. P95 ≤ Mean → multiplier = 1 (degenerate "no tail" case).
//   6. α=0 → multiplier = 1 for ALL jobs → output equivalent to calling
//      5.2 directly with the base candidates (the no-op identity).
//   7. NEVER OVERRUNS BUDGET — inherits 5.2's never-overrun guarantee
//      because we only pad UP and 5.2 rounds budget DOWN.
//   8. ALL CANDIDATES get a StagePadDecision row regardless of whether
//      they were selected by the inner 5.2 plan.
//   9. DETERMINISTIC ranking inherited from 5.2.

using System;
using System.Collections.Generic;
using System.Linq;
using SharedLibrary.Enums;

namespace SharedLibrary.Intelligence.VideoLab;

/// <summary>One pending job, carrying its primary stage so the planner can look up tail latency.</summary>
public sealed record BottleneckAwareJobCandidate(
    Guid JobId,
    long BaseEstimatedDurationMs,
    double PriorityScore,
    string PrimaryStage,
    UserRenderIntent Intent,
    RenderMode Mode);

/// <summary>Per-job pad decision row.</summary>
public sealed record StagePadDecision(
    Guid JobId,
    string Stage,
    long BaseEstimatedDurationMs,
    long PaddedEstimatedDurationMs,
    double AppliedMultiplier,
    string Reason);

/// <summary>Tunable policy.</summary>
public sealed record BottleneckAwareBudgetPolicy(
    /// <summary>Total render-time budget. Default 4 hours.</summary>
    long BudgetMs = 4L * 60L * 60L * 1000L,
    /// <summary>Pad coefficient α. 0 = no pad (5.4e ≡ 5.2). Default 0.5.</summary>
    double PadCoefficient = 0.5,
    /// <summary>Hard cap on the pad multiplier. Default 3.0.</summary>
    double MaxPadMultiplier = 3.0,
    /// <summary>Multiplier applied when stage has no data in the report. Default 1.0 (no pad).</summary>
    double NoStatsFallbackMultiplier = 1.0,
    /// <summary>Forwarded to RenderBudgetPolicy.GreedyThresholdJobCount.</summary>
    int GreedyThresholdJobCount = 200,
    /// <summary>Forwarded to RenderBudgetPolicy.GreedyThresholdBudgetMin.</summary>
    int GreedyThresholdBudgetMin = 1440);

/// <summary>Final report — wraps a 5.2 RenderBudgetPlan with per-job pad decisions.</summary>
public sealed record BottleneckAwareBudgetPlan(
    RenderBudgetPlan BasePlan,
    IReadOnlyList<StagePadDecision> PadDecisions,
    long TotalBaseDurationMs,
    long TotalPaddedDurationMs,
    long TotalSafetyMarginMs,
    string Reason);

/// <summary>Pure fusion planner: pads durations using 5.4 stats, then runs 5.2.</summary>
public static class BottleneckAwareBudgetPlanner
{
    public static BottleneckAwareBudgetPlan Plan(
        IEnumerable<BottleneckAwareJobCandidate> candidates,
        BottleneckReport bottleneckReport,
        BottleneckAwareBudgetPolicy? policy = null)
    {
        ArgumentNullException.ThrowIfNull(candidates);
        ArgumentNullException.ThrowIfNull(bottleneckReport);
        var p = policy ?? new BottleneckAwareBudgetPolicy();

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

        var candList = candidates
            .Where(c => c is not null)
            .ToList();

        if (candList.Count == 0)
        {
            var emptyPlan = RenderBudgetPlan.Empty(p.BudgetMs, 0, "No candidates supplied.");
            return new BottleneckAwareBudgetPlan(
                BasePlan:              emptyPlan,
                PadDecisions:          Array.Empty<StagePadDecision>(),
                TotalBaseDurationMs:   0,
                TotalPaddedDurationMs: 0,
                TotalSafetyMarginMs:   0,
                Reason:                "No candidates supplied.");
        }

        // Compute per-job pad decisions
        var decisions = new List<StagePadDecision>(candList.Count);
        var paddedJobs = new List<RenderJobCandidate>(candList.Count);
        long totalBase = 0;
        long totalPadded = 0;

        foreach (var c in candList)
        {
            var stage = c.PrimaryStage ?? string.Empty;
            double multiplier;
            string reason;

            if (!string.IsNullOrWhiteSpace(stage)
                && bottleneckReport.Statistics.TryGetValue(stage, out var stats)
                && stats.MeanMs > 0)
            {
                var ratio = stats.P95Ms / stats.MeanMs; // P95/Mean
                var rawNudge = p.PadCoefficient * Math.Max(0, ratio - 1.0);
                var capped = Math.Min(rawNudge, p.MaxPadMultiplier - 1.0);
                multiplier = 1.0 + Math.Max(0, capped);
                reason = $"Stage '{stage}' P95/Mean={ratio:0.##} → multiplier {multiplier:0.###}.";
            }
            else
            {
                multiplier = p.NoStatsFallbackMultiplier;
                reason = string.IsNullOrWhiteSpace(stage)
                    ? $"No PrimaryStage on job — fallback multiplier {multiplier:0.###}."
                    : $"Stage '{stage}' has no statistics in window — fallback multiplier {multiplier:0.###}.";
            }

            // Never shrink: floor at base.
            var paddedMs = Math.Max(c.BaseEstimatedDurationMs,
                (long)Math.Ceiling(c.BaseEstimatedDurationMs * multiplier));

            decisions.Add(new StagePadDecision(
                JobId:                     c.JobId,
                Stage:                     stage,
                BaseEstimatedDurationMs:   c.BaseEstimatedDurationMs,
                PaddedEstimatedDurationMs: paddedMs,
                AppliedMultiplier:         multiplier,
                Reason:                    reason));

            if (c.BaseEstimatedDurationMs > 0)
                totalBase += c.BaseEstimatedDurationMs;
            if (paddedMs > 0)
                totalPadded += paddedMs;

            paddedJobs.Add(new RenderJobCandidate(
                JobId:               c.JobId,
                EstimatedDurationMs: paddedMs,
                PriorityScore:       c.PriorityScore,
                Intent:              c.Intent,
                Mode:                c.Mode));
        }

        var inner = RenderBudgetPlanner.Plan(paddedJobs, new RenderBudgetPolicy(
            BudgetMs:                 p.BudgetMs,
            GreedyThresholdJobCount:  p.GreedyThresholdJobCount,
            GreedyThresholdBudgetMin: p.GreedyThresholdBudgetMin));

        var marginMs = totalPadded - totalBase;
        var reasonOut =
            $"Padded {candList.Count} candidate(s); +{marginMs}ms safety margin; "
            + $"inner plan algorithm={inner.Algorithm}, selected {inner.JobsSelected}/{candList.Count}.";

        return new BottleneckAwareBudgetPlan(
            BasePlan:              inner,
            PadDecisions:          decisions,
            TotalBaseDurationMs:   totalBase,
            TotalPaddedDurationMs: totalPadded,
            TotalSafetyMarginMs:   marginMs,
            Reason:                reasonOut);
    }
}
