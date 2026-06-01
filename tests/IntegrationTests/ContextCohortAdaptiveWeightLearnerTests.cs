using System;
using System.Collections.Generic;
using FluentAssertions;
using SharedLibrary.Enums;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

/// <summary>5.1e: context-cohort pooling — five-tier hierarchical fallback.</summary>
public class ContextCohortAdaptiveWeightLearnerTests
{
    private static readonly DateTimeOffset Now = new(2026, 5, 1, 12, 0, 0, TimeSpan.Zero);

    private const HighImpactActionKind C = HighImpactActionKind.PromoteClusterToVoiceOnly;
    private const HighImpactActionKind U = HighImpactActionKind.UpgradeIngredientMediaForm;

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
        var stamp = at ?? Now.AddDays(-1);
        for (var i = 0; i < approved;  i++) yield return new ContextualActionOutcome(opId, intent, mode, kind, ActionOutcomeDecision.Approved,  stamp);
        for (var i = 0; i < dismissed; i++) yield return new ContextualActionOutcome(opId, intent, mode, kind, ActionOutcomeDecision.Dismissed, stamp);
        for (var i = 0; i < snoozed;   i++) yield return new ContextualActionOutcome(opId, intent, mode, kind, ActionOutcomeDecision.Snoozed,   stamp);
    }

    // ─── Empty / shape ────────────────────────────────────────────────────

    [Fact]
    public void Empty_input_yields_empty_maps_and_initial_fallback()
    {
        var r = ContextCohortAdaptiveWeightLearner.Learn(
            Array.Empty<ContextualActionOutcome>(), Now);

        r.ByContextSlice.Should().BeEmpty();
        r.CohortSlicesLearned.Should().Be(0);
        r.CohortSlicesFallenBack.Should().Be(0);
        r.TotalOutcomesConsidered.Should().Be(0);
        r.Contextual.ByContext.Should().BeEmpty();
    }

    // ─── Cohort independence ──────────────────────────────────────────────

    [Fact]
    public void Two_slices_with_opposite_pooled_preferences_yield_opposite_calibrations()
    {
        // Myth+2.5D slice: community 100% approves clusters
        // News+Slideshow slice: community 100% dismisses clusters
        var outcomes = new List<ContextualActionOutcome>();
        outcomes.AddRange(Block("alice", UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D, C, 3, 0));
        outcomes.AddRange(Block("alice", UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D, U, 3, 0));
        outcomes.AddRange(Block("bob",   UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D, C, 3, 0));
        outcomes.AddRange(Block("bob",   UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D, U, 3, 0));
        outcomes.AddRange(Block("alice", UserRenderIntent.NewsExplainer,    RenderMode.Slideshow,     C, 0, 3));
        outcomes.AddRange(Block("alice", UserRenderIntent.NewsExplainer,    RenderMode.Slideshow,     U, 0, 3));
        outcomes.AddRange(Block("bob",   UserRenderIntent.NewsExplainer,    RenderMode.Slideshow,     C, 0, 3));
        outcomes.AddRange(Block("bob",   UserRenderIntent.NewsExplainer,    RenderMode.Slideshow,     U, 0, 3));

        var r = ContextCohortAdaptiveWeightLearner.Learn(outcomes, Now,
            new AdaptiveWeightPolicy(LearningRate: 0.4, MinOutcomesPerKind: 5));

        var mythSlice = new ContextSlice(UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D);
        var newsSlice = new ContextSlice(UserRenderIntent.NewsExplainer,    RenderMode.Slideshow);

        r.ByContextSlice[mythSlice].Learned.Should().BeTrue();
        r.ByContextSlice[mythSlice].Weights.ClusterWeight.Should().BeApproximately(1.4, 1e-9);
        r.ByContextSlice[newsSlice].Learned.Should().BeTrue();
        r.ByContextSlice[newsSlice].Weights.ClusterWeight.Should().BeApproximately(0.6, 1e-9);
    }

    [Fact]
    public void Cohort_slice_pools_across_operators()
    {
        // Three operators each contribute 2 outcomes per kind on Myth+2.5D.
        // Individually each is below threshold (3 < 5). Slice-pooled = 6 → learns.
        var outcomes = new List<ContextualActionOutcome>();
        outcomes.AddRange(Block("alice", UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D, C, 2, 0));
        outcomes.AddRange(Block("alice", UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D, U, 2, 0));
        outcomes.AddRange(Block("bob",   UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D, C, 2, 0));
        outcomes.AddRange(Block("bob",   UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D, U, 2, 0));
        outcomes.AddRange(Block("carol", UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D, C, 2, 0));
        outcomes.AddRange(Block("carol", UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D, U, 2, 0));

        var r = ContextCohortAdaptiveWeightLearner.Learn(outcomes, Now,
            new AdaptiveWeightPolicy(LearningRate: 0.4, MinOutcomesPerKind: 5));

        // No individual operator's per-(op,intent,mode) bucket learns
        var aliceCtx = new ContextKey("alice", UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D);
        r.Contextual.ByContext[aliceCtx].Learned.Should().BeFalse();

        // But the cohort slice does
        var slice = new ContextSlice(UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D);
        r.ByContextSlice[slice].Learned.Should().BeTrue();
        r.ByContextSlice[slice].ClusterSampleCount.Should().Be(6);
    }

    // ─── 5-tier fallback resolution ───────────────────────────────────────

    [Fact]
    public void Tier1_used_when_specific_context_learned()
    {
        var outcomes = new List<ContextualActionOutcome>();
        outcomes.AddRange(Block("alice", UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D, C, 5, 0));
        outcomes.AddRange(Block("alice", UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D, U, 5, 0));

        var r = ContextCohortAdaptiveWeightLearner.Learn(outcomes, Now,
            new AdaptiveWeightPolicy(LearningRate: 0.4, MinOutcomesPerKind: 5));

        ContextCohortAdaptiveWeightLearner.ResolvedTier(r, "alice",
            UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D)
            .Should().Be(1);
    }

    [Fact]
    public void Tier2_cohort_used_when_specific_context_under_sampled_but_slice_learned()
    {
        // Alice has only 2 outcomes per kind on Myth+2.5D (below threshold 5).
        // Bob and Carol contribute the remaining 4 to push the slice to 6 each → cohort learns.
        // Alice has plenty of OTHER context outcomes too so her per-operator pool ALSO learns,
        // but T2 (cohort) wins over T3 (operator) in the hierarchy.
        var outcomes = new List<ContextualActionOutcome>();
        outcomes.AddRange(Block("alice", UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D, C, 2, 0));
        outcomes.AddRange(Block("alice", UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D, U, 2, 0));
        outcomes.AddRange(Block("bob",   UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D, C, 2, 0));
        outcomes.AddRange(Block("bob",   UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D, U, 2, 0));
        outcomes.AddRange(Block("carol", UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D, C, 2, 0));
        outcomes.AddRange(Block("carol", UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D, U, 2, 0));
        // Alice ALSO has rich data on a different slice — pushes her per-operator pool above threshold
        outcomes.AddRange(Block("alice", UserRenderIntent.NewsExplainer, RenderMode.Slideshow, C, 5, 0));
        outcomes.AddRange(Block("alice", UserRenderIntent.NewsExplainer, RenderMode.Slideshow, U, 5, 0));

        var r = ContextCohortAdaptiveWeightLearner.Learn(outcomes, Now,
            new AdaptiveWeightPolicy(LearningRate: 0.4, MinOutcomesPerKind: 5));

        ContextCohortAdaptiveWeightLearner.ResolvedTier(r, "alice",
            UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D)
            .Should().Be(2);

        var w = ContextCohortAdaptiveWeightLearner.WeightsFor(r, "alice",
            UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D);
        var slice = new ContextSlice(UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D);
        w.Should().Be(r.ByContextSlice[slice].Weights);
    }

    [Fact]
    public void Tier3_operator_used_when_specific_and_cohort_under_sampled_but_operator_learned()
    {
        // Alice has data on TWO slices but EACH slice has only 2 outcomes per kind from her,
        // and no other operator contributed to either slice → cohort can't learn.
        // But Alice's total per-operator pool is 4 → still under 5. Hmm.
        // Tweak: give Alice 3 per kind on each of two slices = 6 total per operator pool. That learns.
        var outcomes = new List<ContextualActionOutcome>();
        outcomes.AddRange(Block("alice", UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D, C, 3, 0));
        outcomes.AddRange(Block("alice", UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D, U, 3, 0));
        outcomes.AddRange(Block("alice", UserRenderIntent.NewsExplainer,    RenderMode.Slideshow,     C, 3, 0));
        outcomes.AddRange(Block("alice", UserRenderIntent.NewsExplainer,    RenderMode.Slideshow,     U, 3, 0));

        var r = ContextCohortAdaptiveWeightLearner.Learn(outcomes, Now,
            new AdaptiveWeightPolicy(LearningRate: 0.4, MinOutcomesPerKind: 5));

        // T1 fails (3 < 5 per slice), T2 fails (cohort = 3 since only Alice contributes)
        var slice = new ContextSlice(UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D);
        r.ByContextSlice[slice].Learned.Should().BeFalse();
        // T3 succeeds (Alice's total per-kind = 6 ≥ 5)
        r.Contextual.PerOperatorFallback.ByOperator["alice"].Learned.Should().BeTrue();

        ContextCohortAdaptiveWeightLearner.ResolvedTier(r, "alice",
            UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D)
            .Should().Be(3);
    }

    [Fact]
    public void Tier4_global_used_when_specific_cohort_and_operator_all_under_sampled()
    {
        // Three operators × tiny per-slice contributions → no T1, no T2, no T3, but global pool = 6.
        var outcomes = new List<ContextualActionOutcome>();
        outcomes.AddRange(Block("alice", UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D, C, 1, 0));
        outcomes.AddRange(Block("alice", UserRenderIntent.NewsExplainer,    RenderMode.Slideshow,     U, 1, 0));
        outcomes.AddRange(Block("bob",   UserRenderIntent.SpiritualCalm,    RenderMode.Slideshow,     C, 1, 0));
        outcomes.AddRange(Block("bob",   UserRenderIntent.KidsAnimated,     RenderMode.Slideshow,     U, 1, 0));
        outcomes.AddRange(Block("carol", UserRenderIntent.HybridCinematic,  RenderMode.WorldSim,      C, 3, 0));
        outcomes.AddRange(Block("carol", UserRenderIntent.HybridCinematic,  RenderMode.WorldSim,      U, 3, 0));
        outcomes.AddRange(Block("dave",  UserRenderIntent.Premium3D,        RenderMode.BlenderParametric, C, 2, 0));
        outcomes.AddRange(Block("dave",  UserRenderIntent.Premium3D,        RenderMode.BlenderParametric, U, 2, 0));

        var r = ContextCohortAdaptiveWeightLearner.Learn(outcomes, Now,
            new AdaptiveWeightPolicy(LearningRate: 0.4, MinOutcomesPerKind: 5));

        // Global pool = 6 cluster + 6 upgrade ≥ 5 → learns
        r.Contextual.PerOperatorFallback.GlobalFallback.Learned.Should().BeTrue();

        // Newcomer eve querying a slice nobody's touched
        ContextCohortAdaptiveWeightLearner.ResolvedTier(r, "eve",
            UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D)
            .Should().Be(4);
    }

    [Fact]
    public void Tier5_used_when_no_tier_learned()
    {
        var outcomes = new List<ContextualActionOutcome>();
        outcomes.AddRange(Block("alice", UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D, C, 1, 0));

        var r = ContextCohortAdaptiveWeightLearner.Learn(outcomes, Now);

        ContextCohortAdaptiveWeightLearner.ResolvedTier(r, "alice",
            UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D)
            .Should().Be(5);

        var w = ContextCohortAdaptiveWeightLearner.WeightsFor(r, "alice",
            UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D);
        w.ClusterWeight.Should().Be(1.0);
        w.UpgradeWeight.Should().Be(1.0);
    }

    // ─── Tier ordering preference ─────────────────────────────────────────

    [Fact]
    public void Tier1_wins_over_Tier2_when_both_learned()
    {
        // Both T1 and T2 learn — but T1 should win.
        var outcomes = new List<ContextualActionOutcome>();
        // Alice: 100% cluster approval on Myth+2.5D → T1 learns ClusterWeight=1.4
        outcomes.AddRange(Block("alice", UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D, C, 5, 0));
        outcomes.AddRange(Block("alice", UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D, U, 5, 0));
        // Bob + Carol: 100% cluster DISMISSAL on Myth+2.5D → cohort would be 5/15 (Alice approve + 10 dismiss)
        outcomes.AddRange(Block("bob",   UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D, C, 0, 5));
        outcomes.AddRange(Block("bob",   UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D, U, 0, 5));
        outcomes.AddRange(Block("carol", UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D, C, 0, 5));
        outcomes.AddRange(Block("carol", UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D, U, 0, 5));

        var r = ContextCohortAdaptiveWeightLearner.Learn(outcomes, Now,
            new AdaptiveWeightPolicy(LearningRate: 0.4, MinOutcomesPerKind: 5));

        ContextCohortAdaptiveWeightLearner.ResolvedTier(r, "alice",
            UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D)
            .Should().Be(1);

        var w = ContextCohortAdaptiveWeightLearner.WeightsFor(r, "alice",
            UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D);
        // Alice's specific weights win — NOT the cohort-pooled (which would be cluster-negative)
        w.ClusterWeight.Should().BeApproximately(1.4, 1e-9);
    }

    [Fact]
    public void Tier2_wins_over_Tier3_when_cohort_and_operator_both_learned()
    {
        // Alice has rich data on TWO slices → her per-operator pool learns (T3).
        // The Myth+2.5D slice ALSO has rich data via cohort (Alice + others) → T2 learns.
        // Querying Myth+2.5D should resolve to T2 (more specific than T3).
        // But Alice individually on Myth+2.5D has only 3 (T1 doesn't learn).
        var outcomes = new List<ContextualActionOutcome>();
        outcomes.AddRange(Block("alice", UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D, C, 3, 0));
        outcomes.AddRange(Block("alice", UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D, U, 3, 0));
        outcomes.AddRange(Block("alice", UserRenderIntent.NewsExplainer,    RenderMode.Slideshow,     C, 5, 0));
        outcomes.AddRange(Block("alice", UserRenderIntent.NewsExplainer,    RenderMode.Slideshow,     U, 5, 0));
        outcomes.AddRange(Block("bob",   UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D, C, 3, 0));
        outcomes.AddRange(Block("bob",   UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D, U, 3, 0));

        var r = ContextCohortAdaptiveWeightLearner.Learn(outcomes, Now,
            new AdaptiveWeightPolicy(LearningRate: 0.4, MinOutcomesPerKind: 5));

        ContextCohortAdaptiveWeightLearner.ResolvedTier(r, "alice",
            UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D)
            .Should().Be(2);
    }

    // ─── Newcomer benefits from cohort even with no operator history ──────

    [Fact]
    public void Newcomer_with_no_history_resolves_to_cohort_when_slice_has_data()
    {
        // Cohort on Myth+2.5D learns — alice and bob have rich slice data.
        // Newcomer eve has ZERO history → T1 fails, T2 (slice cohort) learns, T3 fails (no history),
        // ResolvedTier should be 2 (cohort) — strictly more relevant than the global average.
        var outcomes = new List<ContextualActionOutcome>();
        outcomes.AddRange(Block("alice", UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D, C, 5, 0));
        outcomes.AddRange(Block("alice", UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D, U, 5, 0));
        outcomes.AddRange(Block("bob",   UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D, C, 5, 0));
        outcomes.AddRange(Block("bob",   UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D, U, 5, 0));

        var r = ContextCohortAdaptiveWeightLearner.Learn(outcomes, Now,
            new AdaptiveWeightPolicy(LearningRate: 0.4, MinOutcomesPerKind: 5));

        ContextCohortAdaptiveWeightLearner.ResolvedTier(r, "eve",
            UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D)
            .Should().Be(2);
    }

    // ─── ContextSlice value semantics ─────────────────────────────────────

    [Fact]
    public void ContextSlice_equality_by_value()
    {
        var a = new ContextSlice(UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D);
        var b = new ContextSlice(UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D);
        var c = new ContextSlice(UserRenderIntent.NewsExplainer,    RenderMode.Parallax2_5D);

        a.Should().Be(b);
        a.Should().NotBe(c);
        a.GetHashCode().Should().Be(b.GetHashCode());
    }

    // ─── Inherited semantics ──────────────────────────────────────────────

    [Fact]
    public void Snoozed_inherited_at_cohort_tier()
    {
        // Cohort gets 3 approved + 2 snoozed per kind across two operators.
        // Snoozed counts toward sample threshold, doesn't change rate.
        var outcomes = new List<ContextualActionOutcome>();
        outcomes.AddRange(Block("alice", UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D, C, 2, 0, snoozed: 1));
        outcomes.AddRange(Block("alice", UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D, U, 2, 0, snoozed: 1));
        outcomes.AddRange(Block("bob",   UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D, C, 1, 0, snoozed: 1));
        outcomes.AddRange(Block("bob",   UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D, U, 1, 0, snoozed: 1));

        var r = ContextCohortAdaptiveWeightLearner.Learn(outcomes, Now,
            new AdaptiveWeightPolicy(LearningRate: 0.4, MinOutcomesPerKind: 5));

        var slice = new ContextSlice(UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D);
        r.ByContextSlice[slice].Learned.Should().BeTrue();
        r.ByContextSlice[slice].ClusterApprovalRate.Should().BeApproximately(1.0, 1e-9);
        r.ByContextSlice[slice].ClusterSampleCount.Should().Be(5); // 3 approved + 2 snoozed
    }

    [Fact]
    public void Stale_outcomes_filtered_at_cohort_tier()
    {
        var fresh = Now.AddDays(-1);
        var stale = Now.AddDays(-90);
        var outcomes = new List<ContextualActionOutcome>();
        outcomes.AddRange(Block("alice", UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D, C, 3, 0, at: fresh));
        outcomes.AddRange(Block("alice", UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D, U, 3, 0, at: fresh));
        outcomes.AddRange(Block("bob",   UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D, C, 3, 0, at: fresh));
        outcomes.AddRange(Block("bob",   UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D, U, 3, 0, at: fresh));
        // 100 stale dismissals shouldn't drag the cohort down
        outcomes.AddRange(Block("carol", UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D, C, 0, 100, at: stale));

        var r = ContextCohortAdaptiveWeightLearner.Learn(outcomes, Now,
            new AdaptiveWeightPolicy(LearningRate: 0.4, MaxOutcomeAge: TimeSpan.FromDays(30), MinOutcomesPerKind: 5));

        var slice = new ContextSlice(UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D);
        r.ByContextSlice[slice].ClusterApprovalRate.Should().BeApproximately(1.0, 1e-9);
    }

    // ─── Purity ───────────────────────────────────────────────────────────

    [Fact]
    public void Two_runs_with_same_inputs_produce_equal_results()
    {
        var outcomes = new List<ContextualActionOutcome>();
        outcomes.AddRange(Block("alice", UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D, C, 7, 3));
        outcomes.AddRange(Block("alice", UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D, U, 4, 6));
        outcomes.AddRange(Block("bob",   UserRenderIntent.NewsExplainer,    RenderMode.Slideshow,     C, 2, 8));
        outcomes.AddRange(Block("bob",   UserRenderIntent.NewsExplainer,    RenderMode.Slideshow,     U, 9, 1));

        var r1 = ContextCohortAdaptiveWeightLearner.Learn(outcomes, Now);
        var r2 = ContextCohortAdaptiveWeightLearner.Learn(outcomes, Now);

        foreach (var k in r1.ByContextSlice.Keys)
            r1.ByContextSlice[k].Should().Be(r2.ByContextSlice[k]);
    }

    // ─── Feedback loop ────────────────────────────────────────────────────

    [Fact]
    public void Cohort_resolved_weights_drop_into_HighImpactActionFuser()
    {
        // Newcomer eve querying a cohort-rich slice → fuser uses cohort weights.
        var outcomes = new List<ContextualActionOutcome>();
        outcomes.AddRange(Block("alice", UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D, C, 10, 0));
        outcomes.AddRange(Block("alice", UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D, U, 0,  10));
        outcomes.AddRange(Block("bob",   UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D, C, 10, 0));
        outcomes.AddRange(Block("bob",   UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D, U, 0,  10));

        var r = ContextCohortAdaptiveWeightLearner.Learn(outcomes, Now,
            new AdaptiveWeightPolicy(LearningRate: 0.4, MinOutcomesPerKind: 5));

        ContextCohortAdaptiveWeightLearner.ResolvedTier(r, "eve",
            UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D).Should().Be(2);

        var weights = ContextCohortAdaptiveWeightLearner.WeightsFor(r, "eve",
            UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D);

        var clusters = new[]
        {
            new CousinCluster(
                StructuralFingerprint: "fp-x", RenderCount: 3, DistinctScriptCount: 2,
                Intent: UserRenderIntent.MythologicalEpic, DominantMode: RenderMode.Parallax2_5D,
                TotalWallTimeMs: (long)TimeSpan.FromMinutes(60).TotalMilliseconds,
                RedundantWallTimeMs: (long)TimeSpan.FromMinutes(30).TotalMilliseconds,
                EstimatedSavingsMs: (long)TimeSpan.FromMinutes(30).TotalMilliseconds,
                EarliestCompletedUtc: Now.AddDays(-1), LatestCompletedUtc: Now,
                JobIds: Array.Empty<Guid>()),
        };
        var upgrades = new[]
        {
            new MediaFormUpgradeRecommendation(
                Role: "character", Identity: "ing-1",
                FromForm: AssetMediaForm.Image, ToForm: AssetMediaForm.Model3D,
                DistinctJobCount: 12, TotalAppearances: 12,
                DominantFormShare: 0.9, Strength: 0.5, Reason: "test"),
        };

        var fused = HighImpactActionFuser.Fuse(clusters, upgrades,
            new HighImpactFuserPolicy(MaxActionsReturned: 5, Weights: weights));

        // Cohort says cluster bias → cluster wins
        fused.Actions[0].Kind.Should().Be(HighImpactActionKind.PromoteClusterToVoiceOnly);
    }

    // ─── Input guards ─────────────────────────────────────────────────────

    [Fact]
    public void Null_outcomes_throws()
    {
        var act = () => ContextCohortAdaptiveWeightLearner.Learn(null!, Now);
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void WeightsFor_null_result_throws()
    {
        var act = () => ContextCohortAdaptiveWeightLearner.WeightsFor(
            null!, "alice", UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D);
        act.Should().Throw<ArgumentNullException>();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void WeightsFor_null_or_whitespace_operator_throws(string? id)
    {
        var r = ContextCohortAdaptiveWeightLearner.Learn(Array.Empty<ContextualActionOutcome>(), Now);
        var act = () => ContextCohortAdaptiveWeightLearner.WeightsFor(
            r, id!, UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D);
        act.Should().Throw<ArgumentException>().WithParameterName("operatorId");
    }

    [Fact]
    public void ResolvedTier_null_result_throws()
    {
        var act = () => ContextCohortAdaptiveWeightLearner.ResolvedTier(
            null!, "alice", UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D);
        act.Should().Throw<ArgumentNullException>();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void ResolvedTier_null_or_whitespace_operator_throws(string? id)
    {
        var r = ContextCohortAdaptiveWeightLearner.Learn(Array.Empty<ContextualActionOutcome>(), Now);
        var act = () => ContextCohortAdaptiveWeightLearner.ResolvedTier(
            r, id!, UserRenderIntent.MythologicalEpic, RenderMode.Parallax2_5D);
        act.Should().Throw<ArgumentException>().WithParameterName("operatorId");
    }

    // ─── Namespace lint ───────────────────────────────────────────────────

    [Fact]
    public void Types_live_in_VideoLab_namespace()
    {
        typeof(ContextCohortAdaptiveWeightLearner).Namespace
            .Should().Be("SharedLibrary.Intelligence.VideoLab");
        typeof(ContextCohortWeightResult).Namespace
            .Should().Be("SharedLibrary.Intelligence.VideoLab");
        typeof(ContextSlice).Namespace
            .Should().Be("SharedLibrary.Intelligence.VideoLab");
    }
}
