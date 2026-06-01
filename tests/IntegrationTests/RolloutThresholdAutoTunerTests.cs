using System;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class RolloutThresholdAutoTunerTests
{
    private static RolloutSimulationReport Sim(long costDelta, long budgetDelta, int rejected, int selected)
    {
        var basePolicy = new ClusterAwareBudgetPolicy();
        var apply = new PolicyMutationApplyReport(
            BasePolicy: basePolicy, MutatedPolicy: basePolicy,
            AppliedMutations: Array.Empty<AppliedMutation>(),
            AppliedCount: 0, SkippedCount: 0,
            Reason: "t", AppliedPolicy: PolicyMutationApplyPolicy.Default);
        var emptyPlan = ClusterAwareBudgetPlanner.Plan(
            Array.Empty<ClusterAwareJobCandidate>(),
            BottleneckReport.Empty(DateTimeOffset.UtcNow.AddHours(-1), DateTimeOffset.UtcNow, "x"),
            basePolicy);
        var cf = new CounterFactualReport(
            BaselinePlan: emptyPlan, MutatedPlan: emptyPlan,
            NewlySelectedJobCount: selected, NewlyRejectedJobCount: rejected,
            NewlySelectedClusterCount: 0, NewlyRejectedClusterCount: 0,
            BudgetDeltaMs: budgetDelta, TotalCostDeltaMs: costDelta, TotalSavingsDeltaMs: 0,
            JobDeltas: Array.Empty<CounterFactualJobDelta>(),
            ClusterDeltas: Array.Empty<CounterFactualClusterDelta>(),
            Reason: "t", AppliedPolicy: CounterFactualPolicy.Default);
        return new RolloutSimulationReport(
            ApplyReport: apply, CounterFactualReport: cf,
            RecommendationsConsidered: 0, RecommendationsApplied: 0, RecommendationsSkipped: 0,
            NewlySelectedJobCount: selected, NewlyRejectedJobCount: rejected,
            BudgetDeltaMs: budgetDelta, TotalCostDeltaMs: costDelta,
            Reason: "t", AppliedPolicy: RolloutPolicy.Default);
    }

    [Fact]
    public void Null_throws()
        => Assert.Throws<ArgumentNullException>(() => RolloutThresholdAutoTuner.Tune(null!));

    [Fact]
    public void Too_few_samples_returns_fallback_invalid()
    {
        var r = RolloutThresholdAutoTuner.Tune(new[] { Sim(1, 1, 0, 0) });
        Assert.False(r.IsTuningValid);
        Assert.Same(RolloutRiskPolicy.Default, r.TunedPolicy);
    }

    [Fact]
    public void Tunes_to_p90_of_history()
    {
        // 10 samples of cost spikes 1..10 (millions ms). p90 index = (10-1)*0.9 = 8 → value=9_000_000.
        var history = new RolloutSimulationReport[10];
        for (int i = 0; i < 10; i++)
            history[i] = Sim(costDelta: (i + 1) * 1_000_000, budgetDelta: 0, rejected: 0, selected: 0);
        var r = RolloutThresholdAutoTuner.Tune(history);
        Assert.True(r.IsTuningValid);
        Assert.Equal(9_000_000, r.TunedPolicy.MaxCostSpikeMs);
    }

    [Fact]
    public void Negative_budget_drops_tracked_as_shrinkage()
    {
        var history = new RolloutSimulationReport[5];
        for (int i = 0; i < 5; i++)
            history[i] = Sim(costDelta: 0, budgetDelta: -(i + 1) * 1_000_000, rejected: 0, selected: 0);
        var r = RolloutThresholdAutoTuner.Tune(history);
        Assert.True(r.IsTuningValid);
        Assert.True(r.TunedPolicy.MaxBudgetShrinkageMs > 0);
    }

    [Fact]
    public void Net_loss_p90_picked()
    {
        var history = new RolloutSimulationReport[10];
        for (int i = 0; i < 10; i++)
            history[i] = Sim(costDelta: 0, budgetDelta: 0, rejected: i + 1, selected: 0);
        var r = RolloutThresholdAutoTuner.Tune(history);
        Assert.Equal(9, r.TunedPolicy.MaxNetJobLoss);
    }

    [Fact]
    public void Reason_carries_namespace()
    {
        var r = RolloutThresholdAutoTuner.Tune(Array.Empty<RolloutSimulationReport>());
        Assert.Contains("VL.cog.threshold-tune", r.Reason);
    }

    [Fact]
    public void Determinism()
    {
        var history = new RolloutSimulationReport[5];
        for (int i = 0; i < 5; i++) history[i] = Sim(1, 1, 0, 0);
        var a = RolloutThresholdAutoTuner.Tune(history);
        var b = RolloutThresholdAutoTuner.Tune(history);
        Assert.Equal(a.TunedPolicy.MaxCostSpikeMs, b.TunedPolicy.MaxCostSpikeMs);
    }
}
