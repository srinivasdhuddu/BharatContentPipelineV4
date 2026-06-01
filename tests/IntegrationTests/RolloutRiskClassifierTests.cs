using System;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class RolloutRiskClassifierTests
{
    private static RolloutSimulationReport Synthetic(
        int newlySelected = 0, int newlyRejected = 0,
        long budgetDelta = 0, long costDelta = 0,
        int applied = 0, int skipped = 0)
    {
        var basePolicy = new ClusterAwareBudgetPolicy();
        var apply = new PolicyMutationApplyReport(
            BasePolicy: basePolicy, MutatedPolicy: basePolicy,
            AppliedMutations: Array.Empty<AppliedMutation>(),
            AppliedCount: applied, SkippedCount: skipped,
            Reason: "syn", AppliedPolicy: PolicyMutationApplyPolicy.Default);
        var emptyPlan = ClusterAwareBudgetPlanner.Plan(
            Array.Empty<ClusterAwareJobCandidate>(),
            BottleneckReport.Empty(DateTimeOffset.UtcNow.AddHours(-1), DateTimeOffset.UtcNow, "x"),
            basePolicy);
        var cf = new CounterFactualReport(
            BaselinePlan: emptyPlan, MutatedPlan: emptyPlan,
            NewlySelectedJobCount: newlySelected, NewlyRejectedJobCount: newlyRejected,
            NewlySelectedClusterCount: 0, NewlyRejectedClusterCount: 0,
            BudgetDeltaMs: budgetDelta, TotalCostDeltaMs: costDelta, TotalSavingsDeltaMs: 0,
            JobDeltas: Array.Empty<CounterFactualJobDelta>(),
            ClusterDeltas: Array.Empty<CounterFactualClusterDelta>(),
            Reason: "syn", AppliedPolicy: CounterFactualPolicy.Default);

        return new RolloutSimulationReport(
            ApplyReport: apply, CounterFactualReport: cf,
            RecommendationsConsidered: applied + skipped,
            RecommendationsApplied: applied, RecommendationsSkipped: skipped,
            NewlySelectedJobCount: newlySelected, NewlyRejectedJobCount: newlyRejected,
            BudgetDeltaMs: budgetDelta, TotalCostDeltaMs: costDelta,
            Reason: "syn", AppliedPolicy: RolloutPolicy.Default);
    }

    [Fact]
    public void Null_input_throws()
        => Assert.Throws<ArgumentNullException>(() => RolloutRiskClassifier.Classify(null!));

    [Fact]
    public void Policy_validates_non_negative_thresholds()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new RolloutRiskPolicy(MaxCostSpikeMs: -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new RolloutRiskPolicy(MaxBudgetShrinkageMs: -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new RolloutRiskPolicy(MaxNetJobLoss: -1));
    }

    [Fact]
    public void Trivial_rollout_is_safe()
    {
        var r = RolloutRiskClassifier.Classify(Synthetic());
        Assert.Equal(RolloutRisk.Safe, r.Verdict);
        Assert.Empty(r.Findings);
    }

    [Fact]
    public void Net_job_loss_triggers_risky()
    {
        var r = RolloutRiskClassifier.Classify(Synthetic(newlySelected: 0, newlyRejected: 5));
        Assert.Equal(RolloutRisk.Risky, r.Verdict);
        Assert.Contains(r.Findings, f => f.Trigger == "net-job-loss");
        // Also triggers rejections-without-additions caution.
        Assert.True(r.RiskyCount + r.CautionCount >= 1);
    }

    [Fact]
    public void Cost_spike_triggers_risky()
    {
        // Default MaxCostSpikeMs is 30 min = 1_800_000 ms.
        var r = RolloutRiskClassifier.Classify(Synthetic(costDelta: 5_000_000));
        Assert.Equal(RolloutRisk.Risky, r.Verdict);
        Assert.Contains(r.Findings, f => f.Trigger == "cost-spike");
    }

    [Fact]
    public void Cost_spike_negative_direction_also_triggers()
    {
        var r = RolloutRiskClassifier.Classify(Synthetic(costDelta: -5_000_000));
        Assert.Equal(RolloutRisk.Risky, r.Verdict);
        Assert.Contains(r.Findings, f => f.Trigger == "cost-spike");
    }

    [Fact]
    public void Budget_shrinkage_triggers_risky()
    {
        var r = RolloutRiskClassifier.Classify(Synthetic(budgetDelta: -10_000_000));
        Assert.Equal(RolloutRisk.Risky, r.Verdict);
        Assert.Contains(r.Findings, f => f.Trigger == "budget-shrinkage");
    }

    [Fact]
    public void Skipped_dominates_triggers_caution()
    {
        var r = RolloutRiskClassifier.Classify(Synthetic(applied: 1, skipped: 5));
        Assert.Equal(RolloutRisk.Caution, r.Verdict);
        Assert.Contains(r.Findings, f => f.Trigger == "skipped-dominates");
    }

    [Fact]
    public void Rejections_without_additions_triggers_caution()
    {
        // Use small rejection so net-job-loss threshold (default 0) is the only risky trigger.
        // Bump the net-job-loss threshold so only the caution rule fires.
        var r = RolloutRiskClassifier.Classify(
            Synthetic(newlyRejected: 1, newlySelected: 0),
            new RolloutRiskPolicy(MaxNetJobLoss: 5));
        Assert.Equal(RolloutRisk.Caution, r.Verdict);
        Assert.Contains(r.Findings, f => f.Trigger == "rejections-without-additions");
    }

    [Fact]
    public void Risky_dominates_caution_in_verdict()
    {
        var r = RolloutRiskClassifier.Classify(Synthetic(newlyRejected: 5, applied: 1, skipped: 5));
        Assert.Equal(RolloutRisk.Risky, r.Verdict);
        Assert.True(r.RiskyCount > 0);
        Assert.True(r.CautionCount > 0);
    }

    [Fact]
    public void Reason_carries_namespace_and_verdict()
    {
        var r = RolloutRiskClassifier.Classify(Synthetic());
        Assert.Contains("VL.cog.risk", r.Reason);
        Assert.Contains("Safe", r.Reason);
    }

    [Fact]
    public void AppliedPolicy_default_reference_equal()
    {
        var r = RolloutRiskClassifier.Classify(Synthetic());
        Assert.Same(RolloutRiskPolicy.Default, r.AppliedPolicy);
    }

    [Fact]
    public void Determinism()
    {
        var sim = Synthetic(newlyRejected: 5);
        var a = RolloutRiskClassifier.Classify(sim);
        var b = RolloutRiskClassifier.Classify(sim);
        Assert.Equal(a.Verdict, b.Verdict);
        Assert.Equal(a.RiskyCount, b.RiskyCount);
    }
}
