// ============================================================================
// RolloutRiskClassifier — Innovation 5.8l
// ============================================================================
// TWENTY-SECOND FUSION. The RISK axis. Pure projection over a
// RolloutSimulationReport that classifies the rollout as Safe / Caution /
// Risky based on a small set of operator-tunable thresholds:
//
//   * Net job-loss (NewlyRejected > NewlySelected by margin)         → Risky
//   * Excessive cost-spike (|TotalCostDeltaMs| > MaxCostSpikeMs)     → Risky
//   * Budget shrinkage (BudgetDeltaMs < -MaxBudgetShrinkageMs)       → Risky
//   * Skipped > Applied                                              → Caution
//   * Any newly-rejected jobs with zero newly-selected               → Caution
//
// First lab primitive that issues a deploy/no-deploy verdict on a simulated
// rollout. Pure: no clock, no I/O.
// ============================================================================

using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.VideoLab;

public enum RolloutRisk
{
    Safe = 0,
    Caution = 1,
    Risky = 2,
}

public sealed record RolloutRiskFinding(
    string Trigger,
    RolloutRisk Severity,
    string Description);

public sealed record RolloutRiskPolicy(
    long MaxCostSpikeMs = 30L * 60L * 1000L,        // 30 minutes
    long MaxBudgetShrinkageMs = 60L * 60L * 1000L,   // 60 minutes
    int MaxNetJobLoss = 0)
{
    public static RolloutRiskPolicy Default { get; } = new();

    public long MaxCostSpikeMs { get; init; } = MaxCostSpikeMs >= 0
        ? MaxCostSpikeMs
        : throw new ArgumentOutOfRangeException(nameof(MaxCostSpikeMs));

    public long MaxBudgetShrinkageMs { get; init; } = MaxBudgetShrinkageMs >= 0
        ? MaxBudgetShrinkageMs
        : throw new ArgumentOutOfRangeException(nameof(MaxBudgetShrinkageMs));

    public int MaxNetJobLoss { get; init; } = MaxNetJobLoss >= 0
        ? MaxNetJobLoss
        : throw new ArgumentOutOfRangeException(nameof(MaxNetJobLoss));
}

public sealed record RolloutRiskReport(
    RolloutRisk Verdict,
    IReadOnlyList<RolloutRiskFinding> Findings,
    int RiskyCount,
    int CautionCount,
    string Reason,
    RolloutRiskPolicy AppliedPolicy);

public static class RolloutRiskClassifier
{
    private const string Ns = "VL.cog.risk";

    public static RolloutRiskReport Classify(
        RolloutSimulationReport rollout,
        RolloutRiskPolicy? policy = null)
    {
        if (rollout is null) throw new ArgumentNullException(nameof(rollout));
        policy ??= RolloutRiskPolicy.Default;

        var findings = new List<RolloutRiskFinding>();

        var netJobLoss = rollout.NewlyRejectedJobCount - rollout.NewlySelectedJobCount;
        if (netJobLoss > policy.MaxNetJobLoss)
        {
            findings.Add(new RolloutRiskFinding(
                "net-job-loss", RolloutRisk.Risky,
                $"net loss {netJobLoss} exceeds threshold {policy.MaxNetJobLoss}"));
        }

        if (Math.Abs(rollout.TotalCostDeltaMs) > policy.MaxCostSpikeMs)
        {
            findings.Add(new RolloutRiskFinding(
                "cost-spike", RolloutRisk.Risky,
                $"cost delta {rollout.TotalCostDeltaMs} ms exceeds spike threshold {policy.MaxCostSpikeMs} ms"));
        }

        if (rollout.BudgetDeltaMs < -policy.MaxBudgetShrinkageMs)
        {
            findings.Add(new RolloutRiskFinding(
                "budget-shrinkage", RolloutRisk.Risky,
                $"budget delta {rollout.BudgetDeltaMs} ms exceeds shrinkage threshold {policy.MaxBudgetShrinkageMs} ms"));
        }

        if (rollout.RecommendationsSkipped > rollout.RecommendationsApplied
            && rollout.RecommendationsSkipped > 0)
        {
            findings.Add(new RolloutRiskFinding(
                "skipped-dominates", RolloutRisk.Caution,
                $"skipped={rollout.RecommendationsSkipped} > applied={rollout.RecommendationsApplied}"));
        }

        if (rollout.NewlyRejectedJobCount > 0 && rollout.NewlySelectedJobCount == 0)
        {
            findings.Add(new RolloutRiskFinding(
                "rejections-without-additions", RolloutRisk.Caution,
                $"{rollout.NewlyRejectedJobCount} job(s) rejected with no new selections"));
        }

        int risky = 0, caution = 0;
        foreach (var f in findings)
        {
            if (f.Severity == RolloutRisk.Risky) risky++;
            else if (f.Severity == RolloutRisk.Caution) caution++;
        }

        var verdict = risky > 0 ? RolloutRisk.Risky
                    : caution > 0 ? RolloutRisk.Caution
                    : RolloutRisk.Safe;

        return new RolloutRiskReport(
            Verdict:        verdict,
            Findings:       findings,
            RiskyCount:     risky,
            CautionCount:   caution,
            Reason:         $"{Ns}: verdict={verdict} risky={risky} caution={caution}",
            AppliedPolicy:  policy);
    }
}
