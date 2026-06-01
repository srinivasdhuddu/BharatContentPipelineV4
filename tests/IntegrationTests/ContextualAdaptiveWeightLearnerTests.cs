using System;
using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using SharedLibrary.Enums;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

/// <summary>5.1d: contextual (operator × intent × mode) weight memory + 3-tier fallback.</summary>
public class ContextualAdaptiveWeightLearnerTests
{
    private static readonly DateTimeOffset Now = new(2026, 5, 1, 12, 0, 0, TimeSpan.Zero);

    private static ContextualActionOutcome Out(
        string opId,
        UserRenderIntent intent,
        RenderMode mode,
        HighImpactActionKind kind,
        ActionOutcomeDecision decision,
        DateTimeOffset? at = null)
        => new(opId, intent, mode, kind, decision, at ?? Now.AddDays(-1));

    private static IEnumerable<ContextualActionOutcome> Block(
        string opId,
        UserRenderIntent intent,
        RenderMode mode,
        HighImpactActionKind kind,
        int approved,
        int dismissed,
        int snoozed = 0,
        DateTimeOffset? at = null)
    {
        for (var i = 0; i < approved;  i++) yield return Out(opId, intent, mode, kind, ActionOutcomeDecision.Approved,  at);
        for (var i = 0; i < dismissed; i++) yield return Out(opId, intent, mode, kind, ActionOutcomeDecision.Dismissed, at);
        for (var i = 0; i < snoozed;   i++) yield return Out(opId, intent, mode, kind, ActionOutcomeDecision.Snoozed,   at);
    }

    private const HighImpactActionKind C = HighImpactActionKind.PromoteClusterToVoiceOnly;
    private const HighImpactActionKind U = HighImpactActionKind.UpgradeIngredientMediaForm;

    // ─── empty / shape ─────────────────────────────────────────────────────

    [Fact]
    public void Empty_input_yields_empty_maps_and_initial_fallback()
    {
        var r = ContextualAdaptiveWeightLearner.Learn(
            Array.Empty<ContextualActionOutcome>(), Now);

        r.ByContext.Should().BeEmpty();
        r.ContextsLearned.Should().Be(0);
        r.ContextsFallenBack.Should().Be(0);
        r.TotalOutcomesConsidered.Should().Be(0);
        r.PerOperatorFallback.GlobalFallback.Learned.Should().BeFalse();
    }

    // ─── Context independence ─────────────────────────────────────────────

    [Fact]
    public void Same_operator_opposite_contexts_yield_opposite_calibrations()
    {
        // Alice on (Mythological, 2_5D): loves clusters, hates upgrades
        // Alice on (NewsExplainer, Slideshow): hates clusters, loves upgrades
        var outcomes = new List<ContextualActionOutcome>();
        outcomes.AddRange(Block("alice", UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D, C, approved: 6, dismissed: 0));
        outcomes.AddRange(Block("alice", UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D, U, approved: 0, dismissed: 6));
        outcomes.AddRange(Block("alice", UserRenderIntent.NewsExplainer,    RenderMode.Slideshow,     C, approved: 0, dismissed: 6));
        outcomes.AddRange(Block("alice", UserRenderIntent.NewsExplainer,    RenderMode.Slideshow,     U, approved: 6, dismissed: 0));

        var policy = new AdaptiveWeightPolicy(LearningRate: 0.4, MinOutcomesPerKind: 5);
        var r = ContextualAdaptiveWeightLearner.Learn(outcomes, Now, policy);

        r.ContextsLearned.Should().Be(2);
        r.ContextsFallenBack.Should().Be(0);

        var mythKey = new ContextKey("alice", UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D);
        var newsKey = new ContextKey("alice", UserRenderIntent.NewsExplainer,    RenderMode.Slideshow);

        r.ByContext[mythKey].Weights.ClusterWeight.Should().BeApproximately(1.4, 1e-9);
        r.ByContext[mythKey].Weights.UpgradeWeight.Should().BeApproximately(0.6, 1e-9);
        r.ByContext[newsKey].Weights.ClusterWeight.Should().BeApproximately(0.6, 1e-9);
        r.ByContext[newsKey].Weights.UpgradeWeight.Should().BeApproximately(1.4, 1e-9);
    }

    [Fact]
    public void Per_operator_average_of_opposite_contexts_is_neutral()
    {
        // Same setup as above — Alice's per-operator pool averages opposite contexts to 50/50.
        var outcomes = new List<ContextualActionOutcome>();
        outcomes.AddRange(Block("alice", UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D, C, approved: 6, dismissed: 0));
        outcomes.AddRange(Block("alice", UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D, U, approved: 0, dismissed: 6));
        outcomes.AddRange(Block("alice", UserRenderIntent.NewsExplainer,    RenderMode.Slideshow,     C, approved: 0, dismissed: 6));
        outcomes.AddRange(Block("alice", UserRenderIntent.NewsExplainer,    RenderMode.Slideshow,     U, approved: 6, dismissed: 0));

        var r = ContextualAdaptiveWeightLearner.Learn(outcomes, Now);

        var aliceTier2 = r.PerOperatorFallback.ByOperator["alice"];
        aliceTier2.Learned.Should().BeTrue();
        aliceTier2.ClusterApprovalRate.Should().BeApproximately(0.5, 1e-9);
        aliceTier2.UpgradeApprovalRate.Should().BeApproximately(0.5, 1e-9);
        aliceTier2.Weights.ClusterWeight.Should().BeApproximately(1.0, 1e-9);
    }

    // ─── 3-tier fallback resolution ───────────────────────────────────────

    [Fact]
    public void Tier1_used_when_context_learned()
    {
        var outcomes = new List<ContextualActionOutcome>();
        outcomes.AddRange(Block("alice", UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D, C, approved: 5, dismissed: 0));
        outcomes.AddRange(Block("alice", UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D, U, approved: 5, dismissed: 0));

        var r = ContextualAdaptiveWeightLearner.Learn(outcomes, Now,
            new AdaptiveWeightPolicy(LearningRate: 0.4, MinOutcomesPerKind: 5));

        ContextualAdaptiveWeightLearner.ResolvedTier(r, "alice",
            UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D)
            .Should().Be(1);

        var w = ContextualAdaptiveWeightLearner.WeightsFor(r, "alice",
            UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D);
        w.ClusterWeight.Should().BeApproximately(1.4, 1e-9);
    }

    [Fact]
    public void Tier2_used_when_context_under_sampled_but_operator_learned()
    {
        var outcomes = new List<ContextualActionOutcome>();
        // Alice has TWO contexts, each individually under threshold (3 each) for the cluster kind,
        // but POOLED at the operator level she has 6 total → tier-2 learns.
        outcomes.AddRange(Block("alice", UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D, C, approved: 3, dismissed: 0));
        outcomes.AddRange(Block("alice", UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D, U, approved: 3, dismissed: 0));
        outcomes.AddRange(Block("alice", UserRenderIntent.NewsExplainer,    RenderMode.Slideshow,     C, approved: 3, dismissed: 0));
        outcomes.AddRange(Block("alice", UserRenderIntent.NewsExplainer,    RenderMode.Slideshow,     U, approved: 3, dismissed: 0));

        var r = ContextualAdaptiveWeightLearner.Learn(outcomes, Now,
            new AdaptiveWeightPolicy(LearningRate: 0.4, MinOutcomesPerKind: 5));

        ContextualAdaptiveWeightLearner.ResolvedTier(r, "alice",
            UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D)
            .Should().Be(2);

        var w = ContextualAdaptiveWeightLearner.WeightsFor(r, "alice",
            UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D);
        w.Should().Be(r.PerOperatorFallback.ByOperator["alice"].Weights);
    }

    [Fact]
    public void Tier3_used_when_operator_under_sampled_but_global_learned()
    {
        // Each operator individually below threshold; global pool above threshold.
        var outcomes = new List<ContextualActionOutcome>();
        outcomes.AddRange(Block("alice", UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D, C, approved: 2, dismissed: 0));
        outcomes.AddRange(Block("alice", UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D, U, approved: 2, dismissed: 0));
        outcomes.AddRange(Block("bob",   UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D, C, approved: 2, dismissed: 0));
        outcomes.AddRange(Block("bob",   UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D, U, approved: 2, dismissed: 0));
        outcomes.AddRange(Block("carol", UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D, C, approved: 2, dismissed: 0));
        outcomes.AddRange(Block("carol", UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D, U, approved: 2, dismissed: 0));

        var r = ContextualAdaptiveWeightLearner.Learn(outcomes, Now,
            new AdaptiveWeightPolicy(LearningRate: 0.4, MinOutcomesPerKind: 5));

        // Newcomer dave with NO history at all
        ContextualAdaptiveWeightLearner.ResolvedTier(r, "dave",
            UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D)
            .Should().Be(3);

        var w = ContextualAdaptiveWeightLearner.WeightsFor(r, "dave",
            UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D);
        w.Should().Be(r.PerOperatorFallback.GlobalFallback.Weights);
        r.PerOperatorFallback.GlobalFallback.Learned.Should().BeTrue();
    }

    [Fact]
    public void Tier4_used_when_no_tier_learned()
    {
        // Tiny dataset — nothing learns at any tier.
        var outcomes = new List<ContextualActionOutcome>();
        outcomes.AddRange(Block("alice", UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D, C, approved: 1, dismissed: 0));
        outcomes.AddRange(Block("alice", UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D, U, approved: 1, dismissed: 0));

        var r = ContextualAdaptiveWeightLearner.Learn(outcomes, Now);

        ContextualAdaptiveWeightLearner.ResolvedTier(r, "alice",
            UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D)
            .Should().Be(4);

        var w = ContextualAdaptiveWeightLearner.WeightsFor(r, "alice",
            UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D);
        w.ClusterWeight.Should().Be(1.0);
        w.UpgradeWeight.Should().Be(1.0);
    }

    // ─── Mixed counters ───────────────────────────────────────────────────

    [Fact]
    public void Counters_mix_learned_and_fallen_back_contexts()
    {
        var outcomes = new List<ContextualActionOutcome>();
        // Strong context — learns
        outcomes.AddRange(Block("alice", UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D, C, approved: 5, dismissed: 0));
        outcomes.AddRange(Block("alice", UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D, U, approved: 5, dismissed: 0));
        // Weak context — falls through
        outcomes.AddRange(Block("alice", UserRenderIntent.NewsExplainer, RenderMode.Slideshow, C, approved: 1, dismissed: 0));

        var r = ContextualAdaptiveWeightLearner.Learn(outcomes, Now);

        r.ContextsLearned.Should().Be(1);
        r.ContextsFallenBack.Should().Be(1);
    }

    // ─── Inherited semantics ──────────────────────────────────────────────

    [Fact]
    public void Snoozed_outcomes_inherited_neutrality()
    {
        var outcomes = new List<ContextualActionOutcome>();
        outcomes.AddRange(Block("alice", UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D, C, approved: 3, dismissed: 0, snoozed: 2));
        outcomes.AddRange(Block("alice", UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D, U, approved: 3, dismissed: 0, snoozed: 2));

        var r = ContextualAdaptiveWeightLearner.Learn(outcomes, Now,
            new AdaptiveWeightPolicy(LearningRate: 0.4, MinOutcomesPerKind: 5));

        var key = new ContextKey("alice", UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D);
        r.ByContext[key].Learned.Should().BeTrue();
        r.ByContext[key].ClusterApprovalRate.Should().BeApproximately(1.0, 1e-9);
    }

    [Fact]
    public void Stale_outcomes_filtered_at_every_tier()
    {
        var fresh = Now.AddDays(-1);
        var stale = Now.AddDays(-90);
        var outcomes = new List<ContextualActionOutcome>();
        outcomes.AddRange(Block("alice", UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D, C, approved: 5, dismissed: 0, at: fresh));
        outcomes.AddRange(Block("alice", UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D, U, approved: 5, dismissed: 0, at: fresh));
        outcomes.AddRange(Block("alice", UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D, C, approved: 0, dismissed: 100, at: stale));

        var r = ContextualAdaptiveWeightLearner.Learn(outcomes, Now,
            new AdaptiveWeightPolicy(LearningRate: 0.4, MaxOutcomeAge: TimeSpan.FromDays(30), MinOutcomesPerKind: 5));

        var key = new ContextKey("alice", UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D);
        r.ByContext[key].ClusterApprovalRate.Should().BeApproximately(1.0, 1e-9);
    }

    // ─── ContextKey value semantics ───────────────────────────────────────

    [Fact]
    public void ContextKey_equality_by_value()
    {
        var a = new ContextKey("alice", UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D);
        var b = new ContextKey("alice", UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D);
        var c = new ContextKey("alice", UserRenderIntent.NewsExplainer,    RenderMode.Parallax2_5D);

        a.Should().Be(b);
        a.Should().NotBe(c);
        a.GetHashCode().Should().Be(b.GetHashCode());
    }

    [Fact]
    public void OperatorId_case_sensitive_partitioning_inherited()
    {
        // Same intent+mode, different OperatorId case → separate buckets.
        var outcomes = new List<ContextualActionOutcome>();
        outcomes.AddRange(Block("Alice", UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D, C, approved: 5, dismissed: 0));
        outcomes.AddRange(Block("Alice", UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D, U, approved: 5, dismissed: 0));
        outcomes.AddRange(Block("alice", UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D, C, approved: 0, dismissed: 5));
        outcomes.AddRange(Block("alice", UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D, U, approved: 0, dismissed: 5));

        var r = ContextualAdaptiveWeightLearner.Learn(outcomes, Now);

        var upperKey = new ContextKey("Alice", UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D);
        var lowerKey = new ContextKey("alice", UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D);

        r.ByContext[upperKey].ClusterApprovalRate.Should().BeApproximately(1.0, 1e-9);
        r.ByContext[lowerKey].ClusterApprovalRate.Should().BeApproximately(0.0, 1e-9);
    }

    // ─── Purity ───────────────────────────────────────────────────────────

    [Fact]
    public void Two_runs_with_same_inputs_produce_equal_results()
    {
        var outcomes = new List<ContextualActionOutcome>();
        outcomes.AddRange(Block("alice", UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D, C, approved: 7, dismissed: 3));
        outcomes.AddRange(Block("alice", UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D, U, approved: 4, dismissed: 6));
        outcomes.AddRange(Block("bob",   UserRenderIntent.NewsExplainer,    RenderMode.Slideshow,     C, approved: 2, dismissed: 8));
        outcomes.AddRange(Block("bob",   UserRenderIntent.NewsExplainer,    RenderMode.Slideshow,     U, approved: 9, dismissed: 1));

        var r1 = ContextualAdaptiveWeightLearner.Learn(outcomes, Now);
        var r2 = ContextualAdaptiveWeightLearner.Learn(outcomes, Now);

        foreach (var k in r1.ByContext.Keys)
            r1.ByContext[k].Should().Be(r2.ByContext[k]);
        r1.PerOperatorFallback.GlobalFallback.Should().Be(r2.PerOperatorFallback.GlobalFallback);
    }

    // ─── Feedback loop with 5.1 fuser ─────────────────────────────────────

    [Fact]
    public void Resolved_weights_drop_into_HighImpactActionFuser_per_context()
    {
        // Alice's MYTH context: 100% cluster approval, 100% upgrade dismissal.
        // Alice's NEWS context: opposite.
        var outcomes = new List<ContextualActionOutcome>();
        outcomes.AddRange(Block("alice", UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D, C, approved: 10, dismissed: 0));
        outcomes.AddRange(Block("alice", UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D, U, approved: 0,  dismissed: 10));
        outcomes.AddRange(Block("alice", UserRenderIntent.NewsExplainer,    RenderMode.Slideshow,     C, approved: 0,  dismissed: 10));
        outcomes.AddRange(Block("alice", UserRenderIntent.NewsExplainer,    RenderMode.Slideshow,     U, approved: 10, dismissed: 0));

        var learned = ContextualAdaptiveWeightLearner.Learn(outcomes, Now,
            new AdaptiveWeightPolicy(LearningRate: 0.4, MinOutcomesPerKind: 5));

        var mythWeights = ContextualAdaptiveWeightLearner.WeightsFor(learned, "alice",
            UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D);
        var newsWeights = ContextualAdaptiveWeightLearner.WeightsFor(learned, "alice",
            UserRenderIntent.NewsExplainer, RenderMode.Slideshow);

        // Same underlying clusters + upgrades — only weights differ across contexts.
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

        var mythRanked = HighImpactActionFuser.Fuse(clusters, upgrades,
            new HighImpactFuserPolicy(MaxActionsReturned: 5, Weights: mythWeights));
        var newsRanked = HighImpactActionFuser.Fuse(clusters, upgrades,
            new HighImpactFuserPolicy(MaxActionsReturned: 5, Weights: newsWeights));

        // Same data, opposite ranking — purely from contextual weight memory.
        mythRanked.Actions[0].Kind.Should().Be(HighImpactActionKind.PromoteClusterToVoiceOnly);
        newsRanked.Actions[0].Kind.Should().Be(HighImpactActionKind.UpgradeIngredientMediaForm);
    }

    // ─── Input guards ─────────────────────────────────────────────────────

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Null_or_whitespace_OperatorId_throws_at_record_construction(string? id)
    {
        var act = () => new ContextualActionOutcome(
            id!,
            UserRenderIntent.MythologicalEpic,
            RenderMode.Parallax2_5D,
            C,
            ActionOutcomeDecision.Approved,
            Now);
        act.Should().Throw<ArgumentException>().WithParameterName("operatorId");
    }

    [Fact]
    public void Null_outcomes_throws()
    {
        var act = () => ContextualAdaptiveWeightLearner.Learn(null!, Now);
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void WeightsFor_null_result_throws()
    {
        var act = () => ContextualAdaptiveWeightLearner.WeightsFor(
            null!, "alice", UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D);
        act.Should().Throw<ArgumentNullException>();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void WeightsFor_null_or_whitespace_operator_throws(string? id)
    {
        var r = ContextualAdaptiveWeightLearner.Learn(Array.Empty<ContextualActionOutcome>(), Now);
        var act = () => ContextualAdaptiveWeightLearner.WeightsFor(
            r, id!, UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D);
        act.Should().Throw<ArgumentException>().WithParameterName("operatorId");
    }

    [Fact]
    public void ResolvedTier_null_result_throws()
    {
        var act = () => ContextualAdaptiveWeightLearner.ResolvedTier(
            null!, "alice", UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D);
        act.Should().Throw<ArgumentNullException>();
    }

    // ─── Namespace lint ───────────────────────────────────────────────────

    [Fact]
    public void Types_live_in_VideoLab_namespace()
    {
        typeof(ContextualAdaptiveWeightLearner).Namespace
            .Should().Be("SharedLibrary.Intelligence.VideoLab");
        typeof(ContextualActionOutcome).Namespace
            .Should().Be("SharedLibrary.Intelligence.VideoLab");
        typeof(ContextualWeightResult).Namespace
            .Should().Be("SharedLibrary.Intelligence.VideoLab");
        typeof(ContextKey).Namespace
            .Should().Be("SharedLibrary.Intelligence.VideoLab");
    }
}
