using System;
using System.Collections.Generic;
using System.Linq;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

/// <summary>
/// Innovation 5.8g — Policy Mutation Applier locked properties.
/// SEVENTEENTH FUSION. Folds 5.8f recommendations into a concrete mutated policy.
/// </summary>
public class PolicyMutationApplierTests
{
    private static PolicyMutationRecommendation Rec(string knob, double mult,
        RecommendationUrgency urgency = RecommendationUrgency.Urgent,
        MutationDirection dir = MutationDirection.Increase)
        => new(knob, dir, mult, urgency, "rationale", "axis", 1);

    [Fact]
    public void Null_inputs_throw()
    {
        Assert.Throws<ArgumentNullException>(() =>
            PolicyMutationApplier.Apply(null!, Array.Empty<PolicyMutationRecommendation>()));
        Assert.Throws<ArgumentNullException>(() =>
            PolicyMutationApplier.Apply(new ClusterAwareBudgetPolicy(), null!));
    }

    [Fact]
    public void Apply_policy_validates_max_multipliers()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new PolicyMutationApplyPolicy(MaxBudgetMultiplier: 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PolicyMutationApplyPolicy(MaxPadMultiplier: -1));
    }

    [Fact]
    public void Empty_recommendations_yields_unchanged_policy()
    {
        var basePolicy = new ClusterAwareBudgetPolicy();
        var r = PolicyMutationApplier.Apply(basePolicy, Array.Empty<PolicyMutationRecommendation>());
        Assert.Equal(basePolicy, r.MutatedPolicy);
        Assert.Equal(0, r.AppliedCount);
        Assert.Empty(r.AppliedMutations);
    }

    [Fact]
    public void BudgetMs_increase_applied()
    {
        var basePolicy = new ClusterAwareBudgetPolicy(BudgetMs: 1_000_000);
        var r = PolicyMutationApplier.Apply(basePolicy, new[] { Rec("BudgetMs", 1.20) });
        Assert.Equal(1, r.AppliedCount);
        Assert.Equal(1_200_000, r.MutatedPolicy.BudgetMs);
        Assert.True(r.AppliedMutations[0].WasApplied);
        Assert.Equal(1_000_000, r.AppliedMutations[0].BeforeValue);
        Assert.Equal(1_200_000, r.AppliedMutations[0].AfterValue);
    }

    [Fact]
    public void BudgetMs_multiplier_clamped_by_policy_cap()
    {
        var basePolicy = new ClusterAwareBudgetPolicy(BudgetMs: 1_000_000);
        var apply = new PolicyMutationApplyPolicy(MaxBudgetMultiplier: 1.5);
        var r = PolicyMutationApplier.Apply(basePolicy, new[] { Rec("BudgetMs", 100.0) }, apply);
        // multiplier clamped to 1.5
        Assert.Equal(1_500_000, r.MutatedPolicy.BudgetMs);
    }

    [Fact]
    public void PadCoefficient_decrease_applied()
    {
        var basePolicy = new ClusterAwareBudgetPolicy(PadCoefficient: 0.5);
        var r = PolicyMutationApplier.Apply(basePolicy, new[] {
            Rec("PadCoefficient", 0.8, dir: MutationDirection.Decrease)
        });
        Assert.Equal(1, r.AppliedCount);
        Assert.Equal(0.4, r.MutatedPolicy.PadCoefficient, precision: 5);
    }

    [Fact]
    public void DiscountPerSharedIngredient_applied_no_clamp()
    {
        var basePolicy = new ClusterAwareBudgetPolicy(DiscountPerSharedIngredient: 0.10);
        var r = PolicyMutationApplier.Apply(basePolicy, new[] {
            Rec("DiscountPerSharedIngredient", 0.5, dir: MutationDirection.Decrease)
        });
        Assert.Equal(0.05, r.MutatedPolicy.DiscountPerSharedIngredient, precision: 5);
    }

    [Fact]
    public void JaccardThreshold_clamped_to_unit_interval()
    {
        var basePolicy = new ClusterAwareBudgetPolicy(JaccardThreshold: 0.5);
        var r = PolicyMutationApplier.Apply(basePolicy, new[] { Rec("JaccardThreshold", 5.0) });
        // 0.5 * 5 = 2.5 clamped to 1.0
        Assert.Equal(1.0, r.MutatedPolicy.JaccardThreshold);
    }

    [Fact]
    public void Unknown_knob_is_skipped_with_reason()
    {
        var basePolicy = new ClusterAwareBudgetPolicy();
        var r = PolicyMutationApplier.Apply(basePolicy, new[] { Rec("PrewarmTopK", 1.20) });
        Assert.Equal(0, r.AppliedCount);
        Assert.Equal(1, r.SkippedCount);
        Assert.False(r.AppliedMutations[0].WasApplied);
        Assert.Equal("knob-not-in-ClusterAwareBudgetPolicy", r.AppliedMutations[0].SkipReason);
        Assert.Equal(basePolicy, r.MutatedPolicy);
    }

    [Fact]
    public void ApplyUrgentOnly_skips_recommended_and_advisory()
    {
        var basePolicy = new ClusterAwareBudgetPolicy(BudgetMs: 1_000_000);
        var apply = new PolicyMutationApplyPolicy(ApplyUrgentOnly: true);
        var r = PolicyMutationApplier.Apply(basePolicy, new[] {
            Rec("BudgetMs", 1.20, RecommendationUrgency.Recommended),
            Rec("PadCoefficient", 0.80, RecommendationUrgency.Advisory),
        }, apply);
        Assert.Equal(0, r.AppliedCount);
        Assert.Equal(2, r.SkippedCount);
        Assert.Equal(basePolicy, r.MutatedPolicy);
    }

    [Fact]
    public void Multiple_recommendations_apply_sequentially()
    {
        var basePolicy = new ClusterAwareBudgetPolicy(BudgetMs: 1_000_000, PadCoefficient: 0.5);
        var r = PolicyMutationApplier.Apply(basePolicy, new[] {
            Rec("BudgetMs", 1.20),
            Rec("PadCoefficient", 0.80, dir: MutationDirection.Decrease),
        });
        Assert.Equal(2, r.AppliedCount);
        Assert.Equal(1_200_000, r.MutatedPolicy.BudgetMs);
        Assert.Equal(0.4, r.MutatedPolicy.PadCoefficient, precision: 5);
    }

    [Fact]
    public void BasePolicy_preserved_in_report()
    {
        var basePolicy = new ClusterAwareBudgetPolicy(BudgetMs: 1_000_000);
        var r = PolicyMutationApplier.Apply(basePolicy, new[] { Rec("BudgetMs", 1.20) });
        Assert.Same(basePolicy, r.BasePolicy);
        Assert.NotSame(basePolicy, r.MutatedPolicy);
    }

    [Fact]
    public void AppliedPolicy_default_reference_equal()
    {
        var r = PolicyMutationApplier.Apply(new ClusterAwareBudgetPolicy(),
            Array.Empty<PolicyMutationRecommendation>());
        Assert.Same(PolicyMutationApplyPolicy.Default, r.AppliedPolicy);
    }

    [Fact]
    public void Reason_carries_namespace_and_counts()
    {
        var r = PolicyMutationApplier.Apply(new ClusterAwareBudgetPolicy(), new[] {
            Rec("BudgetMs", 1.20),
            Rec("PrewarmTopK", 1.20),
        });
        Assert.Contains("VL.cog.apply", r.Reason);
        Assert.Contains("applied=1", r.Reason);
        Assert.Contains("skipped=1", r.Reason);
    }

    [Fact]
    public void Determinism()
    {
        var basePolicy = new ClusterAwareBudgetPolicy();
        var recs = new[] { Rec("BudgetMs", 1.20), Rec("PadCoefficient", 0.80, dir: MutationDirection.Decrease) };
        var a = PolicyMutationApplier.Apply(basePolicy, recs);
        var b = PolicyMutationApplier.Apply(basePolicy, recs);
        Assert.Equal(a.MutatedPolicy, b.MutatedPolicy);
        Assert.Equal(a.AppliedCount, b.AppliedCount);
    }
}
