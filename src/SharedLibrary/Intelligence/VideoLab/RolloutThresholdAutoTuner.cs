// ============================================================================
// RolloutThresholdAutoTuner — Innovation 5.9k
// ============================================================================
// THIRTY-THIRD FUSION. The AUTO-TUNE axis. Given a list of historic
// RolloutSimulationReport rows, picks RolloutRiskPolicy thresholds at
// the p90 percentile of observed |TotalCostDeltaMs| and |min(0,
// BudgetDeltaMs)|, and at the p90 of (NewlyRejected - NewlySelected) for
// MaxNetJobLoss. The lab learns its own tolerance from history rather
// than relying on hardcoded operator guesses.
//
// Pure: no clock, no I/O. Deterministic.
// ============================================================================

using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record ThresholdAutoTuneReport(
    RolloutRiskPolicy TunedPolicy,
    int SampleCount,
    bool IsTuningValid,
    string Reason);

public static class RolloutThresholdAutoTuner
{
    private const string Ns = "VL.cog.threshold-tune";

    public static ThresholdAutoTuneReport Tune(
        IReadOnlyList<RolloutSimulationReport> history,
        RolloutRiskPolicy? fallback = null)
    {
        if (history is null) throw new ArgumentNullException(nameof(history));
        fallback ??= RolloutRiskPolicy.Default;

        if (history.Count < 5)
        {
            return new ThresholdAutoTuneReport(
                TunedPolicy:    fallback,
                SampleCount:    history.Count,
                IsTuningValid:  false,
                Reason:         $"{Ns} too-few-samples n={history.Count}");
        }

        var costSpikes  = new long[history.Count];
        var budgetDrops = new long[history.Count];
        var netLosses   = new int[history.Count];
        for (int i = 0; i < history.Count; i++)
        {
            var s = history[i] ?? throw new ArgumentNullException(nameof(history));
            costSpikes[i]  = Math.Abs(s.TotalCostDeltaMs);
            budgetDrops[i] = s.BudgetDeltaMs < 0 ? -s.BudgetDeltaMs : 0;
            netLosses[i]   = Math.Max(0, s.NewlyRejectedJobCount - s.NewlySelectedJobCount);
        }

        long maxCost   = LongP90(costSpikes);
        long maxShrink = LongP90(budgetDrops);
        int  maxLoss   = IntP90(netLosses);

        var tuned = fallback with
        {
            MaxCostSpikeMs        = maxCost,
            MaxBudgetShrinkageMs  = maxShrink,
            MaxNetJobLoss         = maxLoss,
        };

        return new ThresholdAutoTuneReport(
            TunedPolicy:    tuned,
            SampleCount:    history.Count,
            IsTuningValid:  true,
            Reason:         $"{Ns} n={history.Count} p90 cost={maxCost} shrink={maxShrink} loss={maxLoss}");
    }

    private static long LongP90(long[] xs)
    {
        Array.Sort(xs);
        int idx = (int)Math.Floor((xs.Length - 1) * 0.90);
        return xs[idx];
    }

    private static int IntP90(int[] xs)
    {
        Array.Sort(xs);
        int idx = (int)Math.Floor((xs.Length - 1) * 0.90);
        return xs[idx];
    }
}
