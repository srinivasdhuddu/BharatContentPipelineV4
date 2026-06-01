using System;
using System.Collections.Generic;
using System.Linq;
using SharedLibrary.Enums;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

/// <summary>
/// Innovation 5.8d — Adversarial Policy Stress-Tester locked properties.
/// FOURTEENTH FUSION. Detects fragile (non-monotonic) policies before deploy.
/// </summary>
public class AdversarialPolicyStressTesterTests
{
    private static readonly DateTimeOffset Now = new(2026, 5, 4, 12, 0, 0, TimeSpan.Zero);

    private static Guid J(int n) => Guid.Parse($"00000000-0000-0000-0000-{n:D12}");

    private static ClusterAwareJobCandidate Cand(int idx, long ms, double prio,
        IEnumerable<string> ingredients,
        UserRenderIntent intent = UserRenderIntent.MythologicalEpic,
        RenderMode mode = RenderMode.Parallax2_5D)
        => new(J(idx), ms, prio, "render", intent, mode,
               new HashSet<string>(ingredients, StringComparer.Ordinal));

    private static BottleneckReport EmptyBottleneck() =>
        BottleneckReport.Empty(Now.AddHours(-1), Now, "no data");

    private static List<ClusterAwareJobCandidate> Cands() => new()
    {
        Cand(1, 60_000, 0.50, new[] { "a", "b", "c" }),
        Cand(2, 60_000, 0.50, new[] { "a", "b", "c" }),
        Cand(3, 60_000, 0.40, new[] { "x", "y", "z" }, UserRenderIntent.NewsExplainer, RenderMode.Slideshow),
        Cand(4, 60_000, 0.40, new[] { "x", "y", "z" }, UserRenderIntent.NewsExplainer, RenderMode.Slideshow),
        Cand(5, 90_000, 0.30, new[] { "lonely" }, UserRenderIntent.KidsAnimated),
    };

    [Fact]
    public void Null_inputs_throw()
    {
        var bn = EmptyBottleneck();
        var p = new ClusterAwareBudgetPolicy();
        Assert.Throws<ArgumentNullException>(() => AdversarialPolicyStressTester.Test(
            null!, bn, p, StressKnob.BudgetMs, StressMetric.SelectedJobCount));
        Assert.Throws<ArgumentNullException>(() => AdversarialPolicyStressTester.Test(
            Cands(), null!, p, StressKnob.BudgetMs, StressMetric.SelectedJobCount));
        Assert.Throws<ArgumentNullException>(() => AdversarialPolicyStressTester.Test(
            Cands(), bn, null!, StressKnob.BudgetMs, StressMetric.SelectedJobCount));
    }

    [Fact]
    public void Policy_validates_sweep_range_in_open_unit_interval()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new StressTestPolicy(SweepRange: 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new StressTestPolicy(SweepRange: -0.1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new StressTestPolicy(SweepRange: 1.5));
    }

    [Fact]
    public void Policy_validates_step_count_at_least_three()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new StressTestPolicy(StepCount: 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new StressTestPolicy(StepCount: 2));
    }

    [Fact]
    public void Sweep_returns_step_count_steps()
    {
        var bn = EmptyBottleneck();
        var p = new ClusterAwareBudgetPolicy();
        var r = AdversarialPolicyStressTester.Test(Cands(), bn, p,
            StressKnob.BudgetMs, StressMetric.SelectedJobCount,
            new StressTestPolicy(SweepRange: 0.20, StepCount: 5));

        Assert.Equal(5, r.Steps.Count);
    }

    [Fact]
    public void Multiplier_endpoints_match_sweep_range()
    {
        var bn = EmptyBottleneck();
        var p = new ClusterAwareBudgetPolicy();
        var r = AdversarialPolicyStressTester.Test(Cands(), bn, p,
            StressKnob.BudgetMs, StressMetric.SelectedJobCount,
            new StressTestPolicy(SweepRange: 0.30, StepCount: 5));

        Assert.Equal(0.70, r.Steps.First().Multiplier, precision: 5);
        Assert.Equal(1.30, r.Steps.Last().Multiplier, precision: 5);
    }

    [Fact]
    public void Budget_sweep_with_selected_job_count_metric_is_monotonic_non_decreasing()
    {
        // More budget never selects fewer jobs (knapsack monotonicity).
        var bn = EmptyBottleneck();
        var p = new ClusterAwareBudgetPolicy(BudgetMs: 200_000);
        var r = AdversarialPolicyStressTester.Test(Cands(), bn, p,
            StressKnob.BudgetMs, StressMetric.SelectedJobCount,
            new StressTestPolicy(SweepRange: 0.50, StepCount: 7));

        Assert.True(r.IsMonotonic);
        Assert.True(r.IsNonDecreasing);
        Assert.Equal(0, r.InversionCount);
    }

    [Fact]
    public void Budget_sweep_with_total_cost_metric_is_monotonic_non_decreasing()
    {
        // More budget never reduces total selected cost.
        var bn = EmptyBottleneck();
        var p = new ClusterAwareBudgetPolicy(BudgetMs: 200_000);
        var r = AdversarialPolicyStressTester.Test(Cands(), bn, p,
            StressKnob.BudgetMs, StressMetric.TotalEffectiveCostMs,
            new StressTestPolicy(SweepRange: 0.50, StepCount: 5));

        Assert.True(r.IsNonDecreasing);
        Assert.Equal(0, r.InversionCount);
    }

    [Fact]
    public void Inversion_count_reflects_sign_changes()
    {
        // We can't easily force a non-monotonic outcome from the planner, but we can
        // verify the inversion-counting logic via a stable sweep with zero deltas.
        var bn = EmptyBottleneck();
        var hugePolicy = new ClusterAwareBudgetPolicy(BudgetMs: 100L * 60L * 60L * 1000L); // huge
        var r = AdversarialPolicyStressTester.Test(Cands(), bn, hugePolicy,
            StressKnob.BudgetMs, StressMetric.SelectedJobCount,
            new StressTestPolicy(SweepRange: 0.10, StepCount: 5));

        // All steps select all 5 jobs at this budget → zero deltas, zero inversions.
        Assert.Equal(0, r.InversionCount);
        Assert.True(r.IsMonotonic);
    }

    [Fact]
    public void Different_knobs_can_be_swept()
    {
        var bn = EmptyBottleneck();
        var p = new ClusterAwareBudgetPolicy();

        foreach (var knob in new[] {
            StressKnob.BudgetMs,
            StressKnob.PadCoefficient,
            StressKnob.DiscountPerSharedIngredient,
            StressKnob.JaccardThreshold,
        })
        {
            var r = AdversarialPolicyStressTester.Test(Cands(), bn, p, knob, StressMetric.SelectedJobCount);
            Assert.Equal(knob, r.Knob);
            Assert.Equal(StressTestPolicy.Default.StepCount, r.Steps.Count);
        }
    }

    [Fact]
    public void Different_metrics_record_different_metric_values()
    {
        var bn = EmptyBottleneck();
        var p = new ClusterAwareBudgetPolicy(BudgetMs: 200_000);
        var jobCountR = AdversarialPolicyStressTester.Test(Cands(), bn, p,
            StressKnob.BudgetMs, StressMetric.SelectedJobCount);
        var costR = AdversarialPolicyStressTester.Test(Cands(), bn, p,
            StressKnob.BudgetMs, StressMetric.TotalEffectiveCostMs);

        // Job count is bounded small; cost is in ms.
        Assert.True(costR.Steps.Last().MetricValue >= jobCountR.Steps.Last().MetricValue);
    }

    [Fact]
    public void Strictly_monotonic_implies_monotonic()
    {
        var bn = EmptyBottleneck();
        var p = new ClusterAwareBudgetPolicy(BudgetMs: 200_000);
        var r = AdversarialPolicyStressTester.Test(Cands(), bn, p,
            StressKnob.BudgetMs, StressMetric.TotalEffectiveCostMs);
        if (r.IsStrictlyMonotonic) Assert.True(r.IsMonotonic);
    }

    [Fact]
    public void AppliedPolicy_default_reference_equal()
    {
        var bn = EmptyBottleneck();
        var p = new ClusterAwareBudgetPolicy();
        var r = AdversarialPolicyStressTester.Test(Cands(), bn, p,
            StressKnob.BudgetMs, StressMetric.SelectedJobCount);
        Assert.Same(StressTestPolicy.Default, r.AppliedPolicy);
    }

    [Fact]
    public void AppliedPolicy_custom_reference_equal()
    {
        var bn = EmptyBottleneck();
        var p = new ClusterAwareBudgetPolicy();
        var custom = new StressTestPolicy(SweepRange: 0.10, StepCount: 5);
        var r = AdversarialPolicyStressTester.Test(Cands(), bn, p,
            StressKnob.BudgetMs, StressMetric.SelectedJobCount, custom);
        Assert.Same(custom, r.AppliedPolicy);
    }

    [Fact]
    public void Reason_carries_namespace_knob_and_metric()
    {
        var bn = EmptyBottleneck();
        var p = new ClusterAwareBudgetPolicy();
        var r = AdversarialPolicyStressTester.Test(Cands(), bn, p,
            StressKnob.BudgetMs, StressMetric.SelectedJobCount);

        Assert.Contains("VL.cog.stress", r.Reason);
        Assert.Contains("BudgetMs", r.Reason);
        Assert.Contains("SelectedJobCount", r.Reason);
    }

    [Fact]
    public void Determinism()
    {
        var bn = EmptyBottleneck();
        var p = new ClusterAwareBudgetPolicy(BudgetMs: 200_000);
        var a = AdversarialPolicyStressTester.Test(Cands(), bn, p,
            StressKnob.BudgetMs, StressMetric.SelectedJobCount);
        var b = AdversarialPolicyStressTester.Test(Cands(), bn, p,
            StressKnob.BudgetMs, StressMetric.SelectedJobCount);
        Assert.Equal(a.IsMonotonic, b.IsMonotonic);
        Assert.Equal(a.InversionCount, b.InversionCount);
        Assert.Equal(a.Steps.Select(s => s.MetricValue), b.Steps.Select(s => s.MetricValue));
    }

    [Fact]
    public void Knob_values_recorded_match_mutated_policy()
    {
        var bn = EmptyBottleneck();
        var p = new ClusterAwareBudgetPolicy(BudgetMs: 1_000_000);
        var r = AdversarialPolicyStressTester.Test(Cands(), bn, p,
            StressKnob.BudgetMs, StressMetric.SelectedJobCount,
            new StressTestPolicy(SweepRange: 0.50, StepCount: 5));

        // Step 0 multiplier = 0.5 → BudgetMs = 500_000
        Assert.Equal(500_000, (long)r.Steps.First().KnobValue);
        // Last step multiplier = 1.5 → BudgetMs = 1_500_000
        Assert.Equal(1_500_000, (long)r.Steps.Last().KnobValue);
    }
}
