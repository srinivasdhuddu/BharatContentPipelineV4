// VL.cog.adaptive.tests — Innovation 5.1b test pack: AdaptiveWeightLearner.
//
// Locks the contract:
//   1. PURE — same outcomes + clock + policy → same weights.
//   2. Empty / no-outcomes → pass-through with Learned=false.
//   3. Insufficient samples per kind → pass-through with Learned=false.
//   4. CALIBRATION FORMULA: target = initial × (1 + LR × (2·rate − 1)).
//      • approval=1.0 → target = initial × (1 + LR)
//      • approval=0.5 → target = initial (no nudge)
//      • approval=0.0 → target = initial × (1 − LR)
//   5. Snoozed outcomes count toward sample threshold but NOT toward
//      approval-rate denominator.
//   6. Weights clamped to [MinWeight, MaxWeight] — high LR + extreme
//      rate cannot push beyond the clamps.
//   7. MaxOutcomeAge filters stale outcomes BEFORE counting.
//   8. Diagnostic fields (sample counts, rates, Reason) populated
//      regardless of Learned status — caller can ALWAYS observe what
//      the learner saw.
//   9. Guards: null outcomes / initial≤0 / LR∉[0,1] / Min≤0 /
//      Max≤Min / MinOutcomesPerKind<1 throw.

using System;
using System.Collections.Generic;
using FluentAssertions;
using SharedLibrary.Intelligence.VideoLab;

namespace IntegrationTests;

public sealed class AdaptiveWeightLearnerTests
{
    private static readonly DateTimeOffset Now = new(2026, 5, 1, 12, 0, 0, TimeSpan.Zero);

    private static ActionOutcome Out(
        HighImpactActionKind kind,
        ActionOutcomeDecision decision,
        DateTimeOffset? at = null) =>
        new(kind, decision, at ?? Now.AddDays(-1));

    private static List<ActionOutcome> Block(
        HighImpactActionKind kind,
        int approved, int dismissed, int snoozed = 0,
        DateTimeOffset? at = null)
    {
        var list = new List<ActionOutcome>();
        for (var i = 0; i < approved; i++)  list.Add(Out(kind, ActionOutcomeDecision.Approved,  at));
        for (var i = 0; i < dismissed; i++) list.Add(Out(kind, ActionOutcomeDecision.Dismissed, at));
        for (var i = 0; i < snoozed; i++)   list.Add(Out(kind, ActionOutcomeDecision.Snoozed,   at));
        return list;
    }

    // ─── empty / safety valve ────────────────────────────────────────

    [Fact]
    public void Learn_empty_outcomes_returns_initial_weights_unlearned()
    {
        var r = AdaptiveWeightLearner.Learn(Array.Empty<ActionOutcome>(), Now);

        r.Learned.Should().BeFalse();
        r.Weights.ClusterWeight.Should().Be(1.0);
        r.Weights.UpgradeWeight.Should().Be(1.0);
        r.OutcomesConsidered.Should().Be(0);
        r.Reason.Should().Contain("pass-through");
    }

    [Fact]
    public void Learn_below_min_samples_per_kind_skips_learning()
    {
        var pop = new List<ActionOutcome>();
        // 5 cluster outcomes, only 2 upgrade outcomes — upgrade below threshold 5
        pop.AddRange(Block(HighImpactActionKind.PromoteClusterToVoiceOnly,  approved: 5, dismissed: 0));
        pop.AddRange(Block(HighImpactActionKind.UpgradeIngredientMediaForm, approved: 2, dismissed: 0));

        var r = AdaptiveWeightLearner.Learn(pop, Now);

        r.Learned.Should().BeFalse();
        r.Weights.ClusterWeight.Should().Be(1.0);
        r.Weights.UpgradeWeight.Should().Be(1.0);
        r.ClusterSampleCount.Should().Be(5);
        r.UpgradeSampleCount.Should().Be(2);
        // diagnostic rates STILL populated even when learning is skipped
        r.ClusterApprovalRate.Should().BeApproximately(1.0, 1e-9);
        r.UpgradeApprovalRate.Should().BeApproximately(1.0, 1e-9);
        r.Reason.Should().Contain("Insufficient samples");
    }

    // ─── calibration formula ─────────────────────────────────────────

    [Fact]
    public void Learn_full_approval_pushes_weights_up_by_learning_rate()
    {
        var pop = new List<ActionOutcome>();
        pop.AddRange(Block(HighImpactActionKind.PromoteClusterToVoiceOnly,  approved: 10, dismissed: 0));
        pop.AddRange(Block(HighImpactActionKind.UpgradeIngredientMediaForm, approved: 10, dismissed: 0));

        var r = AdaptiveWeightLearner.Learn(pop, Now,
            new AdaptiveWeightPolicy(LearningRate: 0.4));

        r.Learned.Should().BeTrue();
        // 1.0 × (1 + 0.4 × (2·1.0 − 1)) = 1.0 × 1.4 = 1.4
        r.Weights.ClusterWeight.Should().BeApproximately(1.4, 1e-9);
        r.Weights.UpgradeWeight.Should().BeApproximately(1.4, 1e-9);
    }

    [Fact]
    public void Learn_full_dismissal_pushes_weights_down_by_learning_rate()
    {
        var pop = new List<ActionOutcome>();
        pop.AddRange(Block(HighImpactActionKind.PromoteClusterToVoiceOnly,  approved: 0, dismissed: 10));
        pop.AddRange(Block(HighImpactActionKind.UpgradeIngredientMediaForm, approved: 0, dismissed: 10));

        var r = AdaptiveWeightLearner.Learn(pop, Now,
            new AdaptiveWeightPolicy(LearningRate: 0.4));

        // 1.0 × (1 + 0.4 × (2·0.0 − 1)) = 1.0 × 0.6 = 0.6
        r.Weights.ClusterWeight.Should().BeApproximately(0.6, 1e-9);
        r.Weights.UpgradeWeight.Should().BeApproximately(0.6, 1e-9);
    }

    [Fact]
    public void Learn_balanced_approval_at_half_yields_no_nudge()
    {
        var pop = new List<ActionOutcome>();
        pop.AddRange(Block(HighImpactActionKind.PromoteClusterToVoiceOnly,  approved: 5, dismissed: 5));
        pop.AddRange(Block(HighImpactActionKind.UpgradeIngredientMediaForm, approved: 5, dismissed: 5));

        var r = AdaptiveWeightLearner.Learn(pop, Now);

        r.Weights.ClusterWeight.Should().BeApproximately(1.0, 1e-9);
        r.Weights.UpgradeWeight.Should().BeApproximately(1.0, 1e-9);
        r.ClusterApprovalRate.Should().BeApproximately(0.5, 1e-9);
    }

    [Fact]
    public void Learn_asymmetric_preference_biases_one_axis_only()
    {
        // Operator approves clusters 80%, dismisses upgrades 80%
        var pop = new List<ActionOutcome>();
        pop.AddRange(Block(HighImpactActionKind.PromoteClusterToVoiceOnly,  approved: 8, dismissed: 2));
        pop.AddRange(Block(HighImpactActionKind.UpgradeIngredientMediaForm, approved: 2, dismissed: 8));

        var r = AdaptiveWeightLearner.Learn(pop, Now,
            new AdaptiveWeightPolicy(LearningRate: 0.5));

        r.ClusterApprovalRate.Should().BeApproximately(0.8, 1e-9);
        r.UpgradeApprovalRate.Should().BeApproximately(0.2, 1e-9);
        // cluster: 1.0 × (1 + 0.5 × (1.6 − 1)) = 1.0 × 1.3 = 1.3
        r.Weights.ClusterWeight.Should().BeApproximately(1.3, 1e-9);
        // upgrade: 1.0 × (1 + 0.5 × (0.4 − 1)) = 1.0 × 0.7 = 0.7
        r.Weights.UpgradeWeight.Should().BeApproximately(0.7, 1e-9);
    }

    // ─── snoozed neutrality ──────────────────────────────────────────

    [Fact]
    public void Learn_snoozed_outcomes_dont_affect_approval_rate()
    {
        var pop = new List<ActionOutcome>();
        // 5 approved + 5 snoozed → approval rate should still be 1.0 (not 0.5),
        // because snoozed are not in the denominator
        pop.AddRange(Block(HighImpactActionKind.PromoteClusterToVoiceOnly,  approved: 5, dismissed: 0, snoozed: 5));
        pop.AddRange(Block(HighImpactActionKind.UpgradeIngredientMediaForm, approved: 5, dismissed: 0, snoozed: 5));

        var r = AdaptiveWeightLearner.Learn(pop, Now,
            new AdaptiveWeightPolicy(LearningRate: 0.4));

        r.ClusterApprovalRate.Should().BeApproximately(1.0, 1e-9);
        r.Weights.ClusterWeight.Should().BeApproximately(1.4, 1e-9);
    }

    [Fact]
    public void Learn_snoozed_outcomes_count_toward_sample_threshold()
    {
        var pop = new List<ActionOutcome>();
        // 3 approved + 3 snoozed = 6 samples (clears threshold of 5)
        // dismissed = 0, so denom = 3 → approvalRate = 1.0
        pop.AddRange(Block(HighImpactActionKind.PromoteClusterToVoiceOnly,  approved: 3, dismissed: 0, snoozed: 3));
        pop.AddRange(Block(HighImpactActionKind.UpgradeIngredientMediaForm, approved: 3, dismissed: 0, snoozed: 3));

        var r = AdaptiveWeightLearner.Learn(pop, Now,
            new AdaptiveWeightPolicy(MinOutcomesPerKind: 5));

        r.Learned.Should().BeTrue("snoozed should count toward sample size");
        r.ClusterSampleCount.Should().Be(6);
    }

    // ─── clamps ──────────────────────────────────────────────────────

    [Fact]
    public void Learn_clamps_at_max_weight_under_high_learning_rate()
    {
        var pop = new List<ActionOutcome>();
        pop.AddRange(Block(HighImpactActionKind.PromoteClusterToVoiceOnly,  approved: 10, dismissed: 0));
        pop.AddRange(Block(HighImpactActionKind.UpgradeIngredientMediaForm, approved: 5,  dismissed: 5));

        var r = AdaptiveWeightLearner.Learn(pop, Now,
            new AdaptiveWeightPolicy(
                InitialClusterWeight: 4.0,
                LearningRate:         1.0,
                MaxWeight:            5.0));

        // raw target = 4.0 × (1 + 1.0 × 1.0) = 8.0 → clamped to 5.0
        r.Weights.ClusterWeight.Should().Be(5.0);
    }

    [Fact]
    public void Learn_clamps_at_min_weight_under_high_dismissal()
    {
        var pop = new List<ActionOutcome>();
        pop.AddRange(Block(HighImpactActionKind.PromoteClusterToVoiceOnly,  approved: 0, dismissed: 10));
        pop.AddRange(Block(HighImpactActionKind.UpgradeIngredientMediaForm, approved: 5, dismissed: 5));

        var r = AdaptiveWeightLearner.Learn(pop, Now,
            new AdaptiveWeightPolicy(
                InitialClusterWeight: 0.5,
                LearningRate:         1.0,
                MinWeight:            0.2));

        // raw target = 0.5 × (1 + 1.0 × −1.0) = 0.0 → clamped to 0.2
        r.Weights.ClusterWeight.Should().Be(0.2);
    }

    // ─── staleness ───────────────────────────────────────────────────

    [Fact]
    public void Learn_max_outcome_age_filters_stale_observations_first()
    {
        var pop = new List<ActionOutcome>();
        // 10 dismissed clusters from 60 days ago — should be filtered
        pop.AddRange(Block(HighImpactActionKind.PromoteClusterToVoiceOnly,
            approved: 0, dismissed: 10, at: Now.AddDays(-60)));
        pop.AddRange(Block(HighImpactActionKind.UpgradeIngredientMediaForm,
            approved: 0, dismissed: 10, at: Now.AddDays(-60)));
        // 5 approved clusters this week
        pop.AddRange(Block(HighImpactActionKind.PromoteClusterToVoiceOnly,
            approved: 5, dismissed: 0, at: Now.AddDays(-2)));
        pop.AddRange(Block(HighImpactActionKind.UpgradeIngredientMediaForm,
            approved: 5, dismissed: 0, at: Now.AddDays(-2)));

        var r = AdaptiveWeightLearner.Learn(pop, Now,
            new AdaptiveWeightPolicy(
                LearningRate:  0.4,
                MaxOutcomeAge: TimeSpan.FromDays(7)));

        r.OutcomesConsidered.Should().Be(10, "stale outcomes filtered");
        r.ClusterApprovalRate.Should().BeApproximately(1.0, 1e-9);
        r.Weights.ClusterWeight.Should().BeApproximately(1.4, 1e-9);
    }

    // ─── purity ──────────────────────────────────────────────────────

    [Fact]
    public void Learn_is_pure_same_inputs_yield_same_output()
    {
        var pop = new List<ActionOutcome>();
        pop.AddRange(Block(HighImpactActionKind.PromoteClusterToVoiceOnly,  approved: 7, dismissed: 3));
        pop.AddRange(Block(HighImpactActionKind.UpgradeIngredientMediaForm, approved: 4, dismissed: 6));

        var a = AdaptiveWeightLearner.Learn(pop, Now);
        var b = AdaptiveWeightLearner.Learn(pop, Now);

        a.Weights.ClusterWeight.Should().Be(b.Weights.ClusterWeight);
        a.Weights.UpgradeWeight.Should().Be(b.Weights.UpgradeWeight);
        a.Learned.Should().Be(b.Learned);
    }

    // ─── feedback-loop integration with 5.1 ──────────────────────────

    [Fact]
    public void Learn_output_drops_into_HighImpactActionFuser_policy_unchanged()
    {
        var pop = new List<ActionOutcome>();
        pop.AddRange(Block(HighImpactActionKind.PromoteClusterToVoiceOnly,  approved: 8, dismissed: 2));
        pop.AddRange(Block(HighImpactActionKind.UpgradeIngredientMediaForm, approved: 2, dismissed: 8));

        var learned = AdaptiveWeightLearner.Learn(pop, Now,
            new AdaptiveWeightPolicy(LearningRate: 0.5));

        // The whole point: feed the learned weights straight into 5.1 with no glue code.
        var fuserPolicy = new HighImpactFuserPolicy(Weights: learned.Weights);
        fuserPolicy.Weights.Should().NotBeNull();
        fuserPolicy.Weights!.ClusterWeight.Should().BeApproximately(1.3, 1e-9);
        fuserPolicy.Weights.UpgradeWeight.Should().BeApproximately(0.7, 1e-9);
    }

    // ─── guards ──────────────────────────────────────────────────────

    [Fact]
    public void Learn_throws_when_outcomes_null()
    {
        var act = () => AdaptiveWeightLearner.Learn(null!, Now);
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Learn_throws_when_initial_weights_not_positive()
    {
        var act = () => AdaptiveWeightLearner.Learn(
            Array.Empty<ActionOutcome>(), Now,
            new AdaptiveWeightPolicy(InitialClusterWeight: 0));
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Learn_throws_when_learning_rate_out_of_range()
    {
        var actHi = () => AdaptiveWeightLearner.Learn(
            Array.Empty<ActionOutcome>(), Now,
            new AdaptiveWeightPolicy(LearningRate: 1.5));
        actHi.Should().Throw<ArgumentOutOfRangeException>();

        var actLo = () => AdaptiveWeightLearner.Learn(
            Array.Empty<ActionOutcome>(), Now,
            new AdaptiveWeightPolicy(LearningRate: -0.1));
        actLo.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Learn_throws_when_min_max_weight_invalid()
    {
        var act = () => AdaptiveWeightLearner.Learn(
            Array.Empty<ActionOutcome>(), Now,
            new AdaptiveWeightPolicy(MinWeight: 2.0, MaxWeight: 1.0));
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Learn_throws_when_min_outcomes_per_kind_below_one()
    {
        var act = () => AdaptiveWeightLearner.Learn(
            Array.Empty<ActionOutcome>(), Now,
            new AdaptiveWeightPolicy(MinOutcomesPerKind: 0));
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    // ─── lint ────────────────────────────────────────────────────────

    [Fact]
    public void AdaptiveWeightLearner_lives_in_VideoLab_namespace()
    {
        typeof(AdaptiveWeightLearner).Namespace
            .Should().Be("SharedLibrary.Intelligence.VideoLab");
        typeof(ActionOutcome).Namespace
            .Should().Be("SharedLibrary.Intelligence.VideoLab");
        typeof(AdaptiveWeightResult).Namespace
            .Should().Be("SharedLibrary.Intelligence.VideoLab");
    }
}
