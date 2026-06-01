// VL.cog.budget.planner — Innovation 5.2: render budget planner.
//
// Operators have a finite daily render-time budget (e.g. 4 hours of
// GPU/CPU wall-clock per day on the rendering tier) and the queue
// always has more pending jobs than the budget can absorb. The
// question is: which SUBSET of pending jobs maximises operator-defined
// priority while staying inside the budget?
//
// That's the classic 0/1 knapsack. Each candidate has:
//   • a "weight"  — EstimatedDurationMs (from 4.9 RenderDecisionEngine)
//   • a "value"   — PriorityScore ∈ [0, 1] (caller computes from
//                    intent priority × view forecast × deadline urgency)
//
// 5.2 ships pure DP at MINUTE granularity (rounding durations UP and
// budget DOWN — conservative, never overruns) with a greedy fallback
// for queues so large the DP table would be cell-explosive.
//
// Locked properties:
//
//   1. PURE — same candidates + policy → same plan.
//   2. NEVER OVERRUNS — selected total ≤ budget (rounded up durations
//      mean some unscheduled slack remains).
//   3. DP is provably optimal vs any subset selection over the same
//      minute-rounded weights. Greedy fallback documented as
//      "approximate — within ~1.5× of optimal in practice".
//   4. ALGORITHM CHOICE is reported on the plan ("DP" vs "Greedy")
//      so the caller knows what guarantee they got.
//   5. DETERMINISTIC TIE-BREAK — when two equal-priority subsets
//      exist, pick the one with FEWER jobs; in greedy, secondary
//      sort by JobId ordinal for repeatability.
//   6. SCALED INTEGER VALUES — priorities × 10_000 cast to int so DP
//      does pure-integer math (no float-comparison drift).

using System;
using System.Collections.Generic;
using System.Linq;
using SharedLibrary.Enums;

namespace SharedLibrary.Intelligence.VideoLab;

/// <summary>One pending render in the operator's queue.</summary>
public sealed record RenderJobCandidate(
    Guid JobId,
    long EstimatedDurationMs,
    double PriorityScore,
    UserRenderIntent Intent,
    RenderMode Mode);

/// <summary>Tunable budget policy.</summary>
public sealed record RenderBudgetPolicy(
    /// <summary>Total render-time budget. Default 4 hours.</summary>
    long BudgetMs = 4L * 60L * 60L * 1000L,
    /// <summary>Above this candidate count, switch to greedy. Default 200.</summary>
    int GreedyThresholdJobCount = 200,
    /// <summary>Above this budget (in minutes), switch to greedy. Default 1440 (24h).</summary>
    int GreedyThresholdBudgetMin = 1440);

/// <summary>The chosen subset + roll-up.</summary>
public sealed record RenderBudgetPlan(
    int CandidatesConsidered,
    int JobsSelected,
    long TotalEstimatedDurationMs,
    long BudgetMs,
    long RemainingBudgetMs,
    double TotalPriorityScore,
    string Algorithm,
    IReadOnlyList<Guid> SelectedJobIds,
    string Reason)
{
    public static RenderBudgetPlan Empty(long budgetMs, int considered, string reason) =>
        new(
            CandidatesConsidered:     considered,
            JobsSelected:             0,
            TotalEstimatedDurationMs: 0,
            BudgetMs:                 budgetMs,
            RemainingBudgetMs:        budgetMs,
            TotalPriorityScore:       0.0,
            Algorithm:                "None",
            SelectedJobIds:           Array.Empty<Guid>(),
            Reason:                   reason);
}

/// <summary>Pure 0/1-knapsack budget-respecting subset picker.</summary>
public static class RenderBudgetPlanner
{
    private const int PriorityScale = 10_000;

    public static RenderBudgetPlan Plan(
        IEnumerable<RenderJobCandidate> candidates,
        RenderBudgetPolicy? policy = null)
    {
        ArgumentNullException.ThrowIfNull(candidates);
        var p = policy ?? new RenderBudgetPolicy();
        if (p.BudgetMs <= 0)
            throw new ArgumentOutOfRangeException(nameof(policy), "BudgetMs must be > 0.");
        if (p.GreedyThresholdJobCount < 1)
            throw new ArgumentOutOfRangeException(nameof(policy), "GreedyThresholdJobCount must be ≥ 1.");
        if (p.GreedyThresholdBudgetMin < 1)
            throw new ArgumentOutOfRangeException(nameof(policy), "GreedyThresholdBudgetMin must be ≥ 1.");

        var raw = candidates.Where(c => c is not null).ToList();
        foreach (var c in raw)
        {
            if (c.PriorityScore < 0 || c.PriorityScore > 1)
                throw new ArgumentOutOfRangeException(nameof(candidates),
                    $"PriorityScore must be in [0,1]; job {c.JobId} = {c.PriorityScore}.");
        }

        var fittable = raw
            .Where(c => c.EstimatedDurationMs > 0)
            .Where(c => c.PriorityScore > 0)
            .Where(c => c.EstimatedDurationMs <= p.BudgetMs)
            .ToList();

        if (fittable.Count == 0)
            return RenderBudgetPlan.Empty(p.BudgetMs, raw.Count,
                "No candidates with positive priority fit the budget.");

        // Conservative rounding: budget DOWN, durations UP.
        var budgetMin = (int)(p.BudgetMs / 60_000L);
        if (budgetMin < 1) budgetMin = 0; // anything below 1 minute can't hold a 1-min item

        var weightsMin = fittable
            .Select(c => (int)Math.Ceiling(c.EstimatedDurationMs / 60_000.0))
            .ToArray();
        var values = fittable
            .Select(c => (int)Math.Round(c.PriorityScore * PriorityScale))
            .ToArray();

        // Drop items that don't fit minute-rounded budget after ceiling
        var keepIdx = new List<int>();
        for (var i = 0; i < fittable.Count; i++)
            if (weightsMin[i] <= budgetMin && values[i] > 0)
                keepIdx.Add(i);

        if (keepIdx.Count == 0)
            return RenderBudgetPlan.Empty(p.BudgetMs, raw.Count,
                "No candidates fit minute-rounded budget.");

        var n = keepIdx.Count;
        var useDp = n <= p.GreedyThresholdJobCount && budgetMin <= p.GreedyThresholdBudgetMin;

        return useDp
            ? SolveDp(fittable, weightsMin, values, keepIdx, budgetMin, p, raw.Count)
            : SolveGreedy(fittable, weightsMin, values, keepIdx, budgetMin, p, raw.Count);
    }

    // ─── DP: optimal 0/1 knapsack with deterministic tie-break ─────────────
    private static RenderBudgetPlan SolveDp(
        IReadOnlyList<RenderJobCandidate> fittable,
        int[] weightsMin,
        int[] values,
        IReadOnlyList<int> keep,
        int budgetMin,
        RenderBudgetPolicy p,
        int candidatesConsidered)
    {
        var n = keep.Count;
        // dp[i,w] = (maxValue, minCount) for first i kept items, capacity w
        var dpVal = new int[n + 1, budgetMin + 1];
        var dpCnt = new int[n + 1, budgetMin + 1];

        for (var i = 1; i <= n; i++)
        {
            var idx = keep[i - 1];
            var wi = weightsMin[idx];
            var vi = values[idx];
            for (var w = 0; w <= budgetMin; w++)
            {
                // Default: skip item i
                dpVal[i, w] = dpVal[i - 1, w];
                dpCnt[i, w] = dpCnt[i - 1, w];
                if (wi <= w)
                {
                    var takeVal = dpVal[i - 1, w - wi] + vi;
                    var takeCnt = dpCnt[i - 1, w - wi] + 1;
                    if (takeVal > dpVal[i, w] ||
                        (takeVal == dpVal[i, w] && takeCnt < dpCnt[i, w]))
                    {
                        dpVal[i, w] = takeVal;
                        dpCnt[i, w] = takeCnt;
                    }
                }
            }
        }

        // Backtrack — same tie rule as forward
        var pickedIdx = new List<int>();
        var wCur = budgetMin;
        for (var i = n; i >= 1; i--)
        {
            var idx = keep[i - 1];
            var wi = weightsMin[idx];
            var vi = values[idx];
            // Was the "take" branch the chosen path?
            if (wi <= wCur)
            {
                var takeVal = dpVal[i - 1, wCur - wi] + vi;
                var takeCnt = dpCnt[i - 1, wCur - wi] + 1;
                var skipVal = dpVal[i - 1, wCur];
                var skipCnt = dpCnt[i - 1, wCur];
                var taken = takeVal > skipVal ||
                            (takeVal == skipVal && takeCnt < skipCnt);
                if (taken)
                {
                    pickedIdx.Add(idx);
                    wCur -= wi;
                }
            }
        }

        return BuildPlan(fittable, pickedIdx, p, candidatesConsidered, "DP",
            $"Optimal subset via 0/1 knapsack DP over {n} candidate(s) at minute granularity.");
    }

    // ─── Greedy: density-sorted, deterministic ────────────────────────────
    private static RenderBudgetPlan SolveGreedy(
        IReadOnlyList<RenderJobCandidate> fittable,
        int[] weightsMin,
        int[] values,
        IReadOnlyList<int> keep,
        int budgetMin,
        RenderBudgetPolicy p,
        int candidatesConsidered)
    {
        var ordered = keep
            .Select(idx => new
            {
                Idx     = idx,
                Cand    = fittable[idx],
                W       = weightsMin[idx],
                V       = values[idx],
                Density = (double)values[idx] / weightsMin[idx],
            })
            .OrderByDescending(x => x.Density)
            .ThenByDescending(x => x.V)
            .ThenBy(x => x.Cand.JobId)
            .ToList();

        var pickedIdx = new List<int>();
        var spent = 0;
        foreach (var x in ordered)
        {
            if (spent + x.W > budgetMin) continue;
            pickedIdx.Add(x.Idx);
            spent += x.W;
        }

        return BuildPlan(fittable, pickedIdx, p, candidatesConsidered, "Greedy",
            $"Approximate subset via density-greedy over {keep.Count} candidate(s) (above DP threshold).");
    }

    // ─── Plan assembly ────────────────────────────────────────────────────
    private static RenderBudgetPlan BuildPlan(
        IReadOnlyList<RenderJobCandidate> fittable,
        IReadOnlyList<int> pickedIdx,
        RenderBudgetPolicy p,
        int candidatesConsidered,
        string algorithm,
        string reason)
    {
        var picked = pickedIdx
            .Select(i => fittable[i])
            .OrderByDescending(c => c.PriorityScore)
            .ThenBy(c => c.JobId)
            .ToList();

        var totalDuration = picked.Sum(c => c.EstimatedDurationMs);
        var totalPriority = picked.Sum(c => c.PriorityScore);

        return new RenderBudgetPlan(
            CandidatesConsidered:     candidatesConsidered,
            JobsSelected:             picked.Count,
            TotalEstimatedDurationMs: totalDuration,
            BudgetMs:                 p.BudgetMs,
            RemainingBudgetMs:        p.BudgetMs - totalDuration,
            TotalPriorityScore:       totalPriority,
            Algorithm:                algorithm,
            SelectedJobIds:           picked.Select(c => c.JobId).ToList(),
            Reason:                   reason);
    }
}
