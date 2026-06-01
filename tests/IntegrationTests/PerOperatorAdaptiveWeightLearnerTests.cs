using System;
using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using SharedLibrary.Enums;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

/// <summary>5.1c: per-operator adaptive weight memory.</summary>
public class PerOperatorAdaptiveWeightLearnerTests
{
    private static readonly DateTimeOffset Now = new(2026, 5, 1, 12, 0, 0, TimeSpan.Zero);

    private static OperatorActionOutcome Out(
        string opId,
        HighImpactActionKind kind,
        ActionOutcomeDecision decision,
        DateTimeOffset? at = null)
        => new(opId, kind, decision, at ?? Now.AddDays(-1));

    private static IEnumerable<OperatorActionOutcome> Block(
        string opId,
        HighImpactActionKind kind,
        int approved,
        int dismissed,
        int snoozed = 0,
        DateTimeOffset? at = null)
    {
        for (var i = 0; i < approved;  i++) yield return Out(opId, kind, ActionOutcomeDecision.Approved,  at);
        for (var i = 0; i < dismissed; i++) yield return Out(opId, kind, ActionOutcomeDecision.Dismissed, at);
        for (var i = 0; i < snoozed;   i++) yield return Out(opId, kind, ActionOutcomeDecision.Snoozed,   at);
    }

    // ─── Empty / global-fallback shape ─────────────────────────────────────

    [Fact]
    public void Empty_input_yields_empty_per_operator_map_and_pass_through_global()
    {
        var r = PerOperatorAdaptiveWeightLearner.Learn(
            Array.Empty<OperatorActionOutcome>(), Now);

        r.ByOperator.Should().BeEmpty();
        r.OperatorsLearned.Should().Be(0);
        r.OperatorsFallenBack.Should().Be(0);
        r.TotalOutcomesConsidered.Should().Be(0);
        r.GlobalFallback.Learned.Should().BeFalse();
        r.GlobalFallback.Weights.ClusterWeight.Should().Be(1.0);
        r.GlobalFallback.Weights.UpgradeWeight.Should().Be(1.0);
    }

    // ─── Partition independence ────────────────────────────────────────────

    [Fact]
    public void Two_operators_with_opposite_preferences_get_opposite_calibrations()
    {
        // Alice: 100% approves clusters, 100% dismisses upgrades
        // Bob:   100% dismisses clusters, 100% approves upgrades
        var outcomes = new List<OperatorActionOutcome>();
        outcomes.AddRange(Block("alice", HighImpactActionKind.PromoteClusterToVoiceOnly,  approved: 6, dismissed: 0));
        outcomes.AddRange(Block("alice", HighImpactActionKind.UpgradeIngredientMediaForm, approved: 0, dismissed: 6));
        outcomes.AddRange(Block("bob",   HighImpactActionKind.PromoteClusterToVoiceOnly,  approved: 0, dismissed: 6));
        outcomes.AddRange(Block("bob",   HighImpactActionKind.UpgradeIngredientMediaForm, approved: 6, dismissed: 0));

        var policy = new AdaptiveWeightPolicy(LearningRate: 0.4, MinOutcomesPerKind: 5);
        var r = PerOperatorAdaptiveWeightLearner.Learn(outcomes, Now, policy);

        r.ByOperator.Should().ContainKeys("alice", "bob");
        r.OperatorsLearned.Should().Be(2);
        r.OperatorsFallenBack.Should().Be(0);
        r.TotalOutcomesConsidered.Should().Be(24);

        // Alice favours clusters
        var alice = r.ByOperator["alice"];
        alice.Learned.Should().BeTrue();
        alice.Weights.ClusterWeight.Should().BeApproximately(1.4, 1e-9);
        alice.Weights.UpgradeWeight.Should().BeApproximately(0.6, 1e-9);

        // Bob favours upgrades
        var bob = r.ByOperator["bob"];
        bob.Learned.Should().BeTrue();
        bob.Weights.ClusterWeight.Should().BeApproximately(0.6, 1e-9);
        bob.Weights.UpgradeWeight.Should().BeApproximately(1.4, 1e-9);
    }

    [Fact]
    public void Pooled_global_fallback_averages_opposite_operators_to_neutral()
    {
        // Same opposite-preferences setup as above — pooled rates are 50/50 → no nudge.
        var outcomes = new List<OperatorActionOutcome>();
        outcomes.AddRange(Block("alice", HighImpactActionKind.PromoteClusterToVoiceOnly,  approved: 6, dismissed: 0));
        outcomes.AddRange(Block("alice", HighImpactActionKind.UpgradeIngredientMediaForm, approved: 0, dismissed: 6));
        outcomes.AddRange(Block("bob",   HighImpactActionKind.PromoteClusterToVoiceOnly,  approved: 0, dismissed: 6));
        outcomes.AddRange(Block("bob",   HighImpactActionKind.UpgradeIngredientMediaForm, approved: 6, dismissed: 0));

        var r = PerOperatorAdaptiveWeightLearner.Learn(outcomes, Now);

        r.GlobalFallback.Learned.Should().BeTrue();
        r.GlobalFallback.ClusterApprovalRate.Should().BeApproximately(0.5, 1e-9);
        r.GlobalFallback.UpgradeApprovalRate.Should().BeApproximately(0.5, 1e-9);
        r.GlobalFallback.Weights.ClusterWeight.Should().BeApproximately(1.0, 1e-9);
        r.GlobalFallback.Weights.UpgradeWeight.Should().BeApproximately(1.0, 1e-9);
    }

    // ─── Per-operator safety valve ─────────────────────────────────────────

    [Fact]
    public void Operator_below_sample_threshold_falls_through_with_initial_weights()
    {
        // Newbie has only 2 outcomes per kind — below threshold of 5.
        var outcomes = new List<OperatorActionOutcome>();
        outcomes.AddRange(Block("newbie", HighImpactActionKind.PromoteClusterToVoiceOnly,  approved: 2, dismissed: 0));
        outcomes.AddRange(Block("newbie", HighImpactActionKind.UpgradeIngredientMediaForm, approved: 2, dismissed: 0));

        var r = PerOperatorAdaptiveWeightLearner.Learn(outcomes, Now);

        var newbie = r.ByOperator["newbie"];
        newbie.Learned.Should().BeFalse();
        newbie.Weights.ClusterWeight.Should().Be(1.0);
        newbie.Weights.UpgradeWeight.Should().Be(1.0);
        r.OperatorsLearned.Should().Be(0);
        r.OperatorsFallenBack.Should().Be(1);
    }

    [Fact]
    public void Some_operators_learn_others_fall_back_in_same_run()
    {
        var outcomes = new List<OperatorActionOutcome>();
        // Senior — plenty of data, biased toward clusters
        outcomes.AddRange(Block("senior", HighImpactActionKind.PromoteClusterToVoiceOnly,  approved: 8, dismissed: 2));
        outcomes.AddRange(Block("senior", HighImpactActionKind.UpgradeIngredientMediaForm, approved: 5, dismissed: 5));
        // Junior — under threshold
        outcomes.AddRange(Block("junior", HighImpactActionKind.PromoteClusterToVoiceOnly,  approved: 1, dismissed: 1));

        var r = PerOperatorAdaptiveWeightLearner.Learn(outcomes, Now);

        r.OperatorsLearned.Should().Be(1);
        r.OperatorsFallenBack.Should().Be(1);
        r.ByOperator["senior"].Learned.Should().BeTrue();
        r.ByOperator["junior"].Learned.Should().BeFalse();
    }

    // ─── WeightsFor lookup helper ──────────────────────────────────────────

    [Fact]
    public void WeightsFor_returns_per_operator_weights_when_learned()
    {
        var outcomes = new List<OperatorActionOutcome>();
        outcomes.AddRange(Block("alice", HighImpactActionKind.PromoteClusterToVoiceOnly,  approved: 10, dismissed: 0));
        outcomes.AddRange(Block("alice", HighImpactActionKind.UpgradeIngredientMediaForm, approved: 0,  dismissed: 10));

        var r = PerOperatorAdaptiveWeightLearner.Learn(outcomes, Now,
            new AdaptiveWeightPolicy(LearningRate: 0.4, MinOutcomesPerKind: 5));

        var w = PerOperatorAdaptiveWeightLearner.WeightsFor(r, "alice");
        w.ClusterWeight.Should().BeApproximately(1.4, 1e-9);
        w.UpgradeWeight.Should().BeApproximately(0.6, 1e-9);
    }

    [Fact]
    public void WeightsFor_returns_global_fallback_for_unknown_operator()
    {
        // Pooled has heavy approval bias on clusters
        var outcomes = new List<OperatorActionOutcome>();
        outcomes.AddRange(Block("alice", HighImpactActionKind.PromoteClusterToVoiceOnly,  approved: 9, dismissed: 1));
        outcomes.AddRange(Block("alice", HighImpactActionKind.UpgradeIngredientMediaForm, approved: 5, dismissed: 5));

        var r = PerOperatorAdaptiveWeightLearner.Learn(outcomes, Now,
            new AdaptiveWeightPolicy(LearningRate: 0.4, MinOutcomesPerKind: 5));

        var w = PerOperatorAdaptiveWeightLearner.WeightsFor(r, "stranger");
        w.Should().Be(r.GlobalFallback.Weights);
    }

    [Fact]
    public void WeightsFor_returns_global_fallback_when_known_operator_did_not_learn()
    {
        // Alice learns; Bob is under threshold but the GLOBAL pool DOES learn
        // because the union has >= 5 of each kind.
        var outcomes = new List<OperatorActionOutcome>();
        outcomes.AddRange(Block("alice", HighImpactActionKind.PromoteClusterToVoiceOnly,  approved: 5, dismissed: 0));
        outcomes.AddRange(Block("alice", HighImpactActionKind.UpgradeIngredientMediaForm, approved: 5, dismissed: 0));
        outcomes.AddRange(Block("bob",   HighImpactActionKind.PromoteClusterToVoiceOnly,  approved: 1, dismissed: 0)); // under threshold
        outcomes.AddRange(Block("bob",   HighImpactActionKind.UpgradeIngredientMediaForm, approved: 1, dismissed: 0));

        var r = PerOperatorAdaptiveWeightLearner.Learn(outcomes, Now);

        r.ByOperator["bob"].Learned.Should().BeFalse();
        r.GlobalFallback.Learned.Should().BeTrue();
        var w = PerOperatorAdaptiveWeightLearner.WeightsFor(r, "bob");
        w.Should().Be(r.GlobalFallback.Weights);
        w.Should().NotBe(r.ByOperator["bob"].Weights); // initial pass-through ≠ pooled-learned
    }

    // ─── OperatorId hygiene ────────────────────────────────────────────────

    [Fact]
    public void OperatorId_is_case_sensitive()
    {
        var outcomes = new List<OperatorActionOutcome>();
        outcomes.AddRange(Block("Alice", HighImpactActionKind.PromoteClusterToVoiceOnly,  approved: 5, dismissed: 0));
        outcomes.AddRange(Block("Alice", HighImpactActionKind.UpgradeIngredientMediaForm, approved: 5, dismissed: 0));
        outcomes.AddRange(Block("alice", HighImpactActionKind.PromoteClusterToVoiceOnly,  approved: 0, dismissed: 5));
        outcomes.AddRange(Block("alice", HighImpactActionKind.UpgradeIngredientMediaForm, approved: 0, dismissed: 5));

        var r = PerOperatorAdaptiveWeightLearner.Learn(outcomes, Now);

        r.ByOperator.Should().ContainKeys("Alice", "alice");
        r.ByOperator["Alice"].ClusterApprovalRate.Should().BeApproximately(1.0, 1e-9);
        r.ByOperator["alice"].ClusterApprovalRate.Should().BeApproximately(0.0, 1e-9);
    }

    [Fact]
    public void OperatorId_is_trimmed_at_record_construction()
    {
        var o = new OperatorActionOutcome("  alice  ",
            HighImpactActionKind.PromoteClusterToVoiceOnly,
            ActionOutcomeDecision.Approved,
            Now);
        o.OperatorId.Should().Be("alice");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Null_or_whitespace_OperatorId_throws(string? id)
    {
        var act = () => new OperatorActionOutcome(id!,
            HighImpactActionKind.PromoteClusterToVoiceOnly,
            ActionOutcomeDecision.Approved,
            Now);
        act.Should().Throw<ArgumentException>().WithParameterName("operatorId");
    }

    // ─── Staleness inherited from 5.1b ─────────────────────────────────────

    [Fact]
    public void Stale_outcomes_outside_window_are_dropped_per_operator()
    {
        var fresh = Now.AddDays(-1);
        var stale = Now.AddDays(-90);
        var outcomes = new List<OperatorActionOutcome>();
        outcomes.AddRange(Block("alice", HighImpactActionKind.PromoteClusterToVoiceOnly,  approved: 5, dismissed: 0, at: fresh));
        outcomes.AddRange(Block("alice", HighImpactActionKind.UpgradeIngredientMediaForm, approved: 5, dismissed: 0, at: fresh));
        // 100 stale dismissals shouldn't drag Alice's rates down at all
        outcomes.AddRange(Block("alice", HighImpactActionKind.PromoteClusterToVoiceOnly,  approved: 0, dismissed: 100, at: stale));

        var r = PerOperatorAdaptiveWeightLearner.Learn(outcomes, Now,
            new AdaptiveWeightPolicy(LearningRate: 0.4, MaxOutcomeAge: TimeSpan.FromDays(30), MinOutcomesPerKind: 5));

        r.ByOperator["alice"].ClusterApprovalRate.Should().BeApproximately(1.0, 1e-9);
        r.ByOperator["alice"].UpgradeApprovalRate.Should().BeApproximately(1.0, 1e-9);
    }

    // ─── Snoozed neutrality inherited ──────────────────────────────────────

    [Fact]
    public void Snoozed_outcomes_count_toward_threshold_but_not_approval_rate()
    {
        var outcomes = new List<OperatorActionOutcome>();
        outcomes.AddRange(Block("alice", HighImpactActionKind.PromoteClusterToVoiceOnly,  approved: 3, dismissed: 0, snoozed: 2));
        outcomes.AddRange(Block("alice", HighImpactActionKind.UpgradeIngredientMediaForm, approved: 3, dismissed: 0, snoozed: 2));

        var r = PerOperatorAdaptiveWeightLearner.Learn(outcomes, Now,
            new AdaptiveWeightPolicy(LearningRate: 0.4, MinOutcomesPerKind: 5));

        var alice = r.ByOperator["alice"];
        alice.Learned.Should().BeTrue();
        alice.ClusterApprovalRate.Should().BeApproximately(1.0, 1e-9);
        alice.Weights.ClusterWeight.Should().BeApproximately(1.4, 1e-9);
    }

    // ─── Purity ────────────────────────────────────────────────────────────

    [Fact]
    public void Two_runs_with_same_inputs_produce_byte_equal_results()
    {
        var outcomes = new List<OperatorActionOutcome>();
        outcomes.AddRange(Block("alice", HighImpactActionKind.PromoteClusterToVoiceOnly,  approved: 7, dismissed: 3));
        outcomes.AddRange(Block("alice", HighImpactActionKind.UpgradeIngredientMediaForm, approved: 4, dismissed: 6));
        outcomes.AddRange(Block("bob",   HighImpactActionKind.PromoteClusterToVoiceOnly,  approved: 2, dismissed: 8));
        outcomes.AddRange(Block("bob",   HighImpactActionKind.UpgradeIngredientMediaForm, approved: 9, dismissed: 1));

        var r1 = PerOperatorAdaptiveWeightLearner.Learn(outcomes, Now);
        var r2 = PerOperatorAdaptiveWeightLearner.Learn(outcomes, Now);

        r1.GlobalFallback.Should().Be(r2.GlobalFallback);
        r1.ByOperator.Keys.Should().Equal(r2.ByOperator.Keys);
        foreach (var key in r1.ByOperator.Keys)
            r1.ByOperator[key].Should().Be(r2.ByOperator[key]);
    }

    // ─── End-to-end feedback loop with 5.1 fuser ───────────────────────────

    [Fact]
    public void Per_operator_weights_drop_into_HighImpactActionFuser_with_no_glue()
    {
        // Alice learned cluster bias; her weights should dominate ranking.
        var outcomes = new List<OperatorActionOutcome>();
        outcomes.AddRange(Block("alice", HighImpactActionKind.PromoteClusterToVoiceOnly,  approved: 10, dismissed: 0));
        outcomes.AddRange(Block("alice", HighImpactActionKind.UpgradeIngredientMediaForm, approved: 0,  dismissed: 10));

        var learned = PerOperatorAdaptiveWeightLearner.Learn(outcomes, Now,
            new AdaptiveWeightPolicy(LearningRate: 0.4, MinOutcomesPerKind: 5));

        var aliceWeights = PerOperatorAdaptiveWeightLearner.WeightsFor(learned, "alice");

        var policy = new HighImpactFuserPolicy(
            ImpactSaturationMs: (long)TimeSpan.FromHours(1).TotalMilliseconds,
            MaxActionsReturned: 5,
            Weights: aliceWeights);

        // Two equally-strong actions on raw scale: a 30-min cluster save vs 0.5 upgrade strength.
        var clusters = new[]
        {
            new CousinCluster(
                StructuralFingerprint: "fp-x",
                RenderCount:           3,
                DistinctScriptCount:   2,
                Intent:                UserRenderIntent.NewsExplainer,
                DominantMode:          RenderMode.Slideshow,
                TotalWallTimeMs:       (long)TimeSpan.FromMinutes(60).TotalMilliseconds,
                RedundantWallTimeMs:   (long)TimeSpan.FromMinutes(30).TotalMilliseconds,
                EstimatedSavingsMs:    (long)TimeSpan.FromMinutes(30).TotalMilliseconds,
                EarliestCompletedUtc:  Now.AddDays(-1),
                LatestCompletedUtc:    Now,
                JobIds:                Array.Empty<Guid>()),
        };
        var upgrades = new[]
        {
            new MediaFormUpgradeRecommendation(
                Role:              "character",
                Identity:          "ing-1",
                FromForm:          AssetMediaForm.Image,
                ToForm:            AssetMediaForm.Model3D,
                DistinctJobCount:  12,
                TotalAppearances:  12,
                DominantFormShare: 0.9,
                Strength:          0.5,
                Reason:            "test"),
        };

        var fused = HighImpactActionFuser.Fuse(clusters, upgrades, policy);

        // Alice's bias means cluster comes first.
        fused.Actions.Should().HaveCount(2);
        fused.Actions[0].Kind.Should().Be(HighImpactActionKind.PromoteClusterToVoiceOnly);
        fused.Actions[1].Kind.Should().Be(HighImpactActionKind.UpgradeIngredientMediaForm);
    }

    // ─── Input guards ──────────────────────────────────────────────────────

    [Fact]
    public void Null_outcomes_throws()
    {
        var act = () => PerOperatorAdaptiveWeightLearner.Learn(null!, Now);
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void WeightsFor_null_result_throws()
    {
        var act = () => PerOperatorAdaptiveWeightLearner.WeightsFor(null!, "alice");
        act.Should().Throw<ArgumentNullException>();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void WeightsFor_null_or_whitespace_operator_throws(string? id)
    {
        var r = PerOperatorAdaptiveWeightLearner.Learn(Array.Empty<OperatorActionOutcome>(), Now);
        var act = () => PerOperatorAdaptiveWeightLearner.WeightsFor(r, id!);
        act.Should().Throw<ArgumentException>().WithParameterName("operatorId");
    }

    // ─── Namespace lint ────────────────────────────────────────────────────

    [Fact]
    public void Type_lives_in_VideoLab_namespace()
    {
        typeof(PerOperatorAdaptiveWeightLearner).Namespace
            .Should().Be("SharedLibrary.Intelligence.VideoLab");
        typeof(OperatorActionOutcome).Namespace
            .Should().Be("SharedLibrary.Intelligence.VideoLab");
        typeof(PerOperatorWeightResult).Namespace
            .Should().Be("SharedLibrary.Intelligence.VideoLab");
    }
}
