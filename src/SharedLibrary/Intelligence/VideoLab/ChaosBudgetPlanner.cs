// ============================================================================
// ChaosBudgetPlanner — Innovation 5.9bp
// ============================================================================
// 90TH FUSION. The CHAOS-BUDGET axis. Given an SLO error budget (in
// minutes) and a series of consumption samples (window-step + minutes
// burned that step), project the burn-rate trajectory and the depletion
// ETA in steps:
//
//   remaining[t]   = budget - cumulativeBurn[t]
//   burnRate       = mean(burnPerStep over samples)
//   depletionETA   = remaining_final / burnRate     (NaN if burnRate <= 0)
//   exhausted      = remaining[T] <= 0
//
// Rows: per-step (Step, Burned, Cumulative, Remaining).
//
// Pure: no I/O, no clock, no DI.
//
// Discipline: §I-2 pure projection · §I-3 math visible · §K rule #5.
// ============================================================================

using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record BurnSample(int Step, double BurnedMinutes)
{
    public int Step { get; } = Step < 0
        ? throw new ArgumentOutOfRangeException(nameof(Step), "Step must be >= 0.")
        : Step;
    public double BurnedMinutes { get; } = BurnedMinutes < 0
        ? throw new ArgumentOutOfRangeException(nameof(BurnedMinutes), "BurnedMinutes must be >= 0.")
        : BurnedMinutes;
}

public sealed record BurnRow(int Step, double Burned, double Cumulative, double Remaining);

public sealed record ChaosBudgetReport(
    int SampleCount,
    double BudgetMinutes,
    double TotalBurned,
    double Remaining,
    double BurnRatePerStep,
    double DepletionEtaSteps,
    bool Exhausted,
    IReadOnlyList<BurnRow> Rows,
    string Reason);

public static class ChaosBudgetPlanner
{
    private const string Ns = "VL.cog.chaosbudget";

    public static ChaosBudgetReport Plan(IEnumerable<BurnSample> samples, double budgetMinutes)
    {
        ArgumentNullException.ThrowIfNull(samples);
        if (budgetMinutes <= 0)
            throw new ArgumentOutOfRangeException(nameof(budgetMinutes), "Budget must be > 0.");

        var arr = samples.OrderBy(s => s.Step).ToArray();
        if (arr.Length == 0)
        {
            return new ChaosBudgetReport(0, budgetMinutes, 0, budgetMinutes, 0, double.PositiveInfinity, false,
                Array.Empty<BurnRow>(),
                $"{Ns}: no samples; budget={budgetMinutes:F2}m intact.");
        }

        var rows = new List<BurnRow>(arr.Length);
        double cumulative = 0;
        foreach (var s in arr)
        {
            cumulative += s.BurnedMinutes;
            rows.Add(new BurnRow(s.Step, s.BurnedMinutes, cumulative, budgetMinutes - cumulative));
        }

        double rate = cumulative / arr.Length;
        double remaining = budgetMinutes - cumulative;
        bool exhausted = remaining <= 0;
        double eta = rate > 0 ? Math.Max(remaining, 0) / rate : double.PositiveInfinity;

        string reason = $"{Ns}: {arr.Length} sample(s); burned={cumulative:F2}m of {budgetMinutes:F2}m, rate={rate:F3}/step, ETA={(double.IsPositiveInfinity(eta) ? "inf" : eta.ToString("F2"))} step(s), exhausted={exhausted}.";
        return new ChaosBudgetReport(arr.Length, budgetMinutes, cumulative, remaining, rate, eta, exhausted, rows, reason);
    }
}
