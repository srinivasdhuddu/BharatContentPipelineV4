// VL.cog.feedback — functional facts for RenderOutcomeJournal (Phase E).
//
// Locks the learning loop: past outcomes → priors → bias on future decisions.
// Each test pins one cell of the contract: empty journal, lookback filter,
// drift clamp, confidence ramp, engine-health rule, ETA-bias composition.

using System;
using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using SharedLibrary.Intelligence.VideoLab;

namespace IntegrationTests;

public sealed class RenderOutcomeJournalTests
{
    private static readonly DateTimeOffset Now = new(2026, 4, 26, 0, 0, 0, TimeSpan.Zero);

    // ─── Builders ────────────────────────────────────────────────────────

    private static JobOutcomeRecord Outcome(
        UserRenderIntent intent,
        bool succeeded,
        long predictedEtaMs = 60_000,
        long actualWallTimeMs = 60_000,
        int sceneCount = 4,
        int blenderSceneCount = 0,
        int fallbackSceneCount = 0,
        int reuseCount = 4,
        int regenerateCount = 0,
        int totalAssetSlots = 4,
        string[]? enginesUsed = null,
        string[]? enginesFailed = null,
        DateTimeOffset? completedAt = null) =>
        new(
            JobId:               Guid.NewGuid(),
            Intent:              intent,
            FinalStage:          succeeded ? JobLifecycleStage.ExportReady : JobLifecycleStage.AssetsInFlight,
            Succeeded:           succeeded,
            PredictedEtaMs:      predictedEtaMs,
            ActualWallTimeMs:    actualWallTimeMs,
            TotalSceneCount:     sceneCount,
            BlenderSceneCount:   blenderSceneCount,
            FallbackSceneCount:  fallbackSceneCount,
            ReuseCount:          reuseCount,
            RegenerateCount:     regenerateCount,
            TotalAssetSlots:     totalAssetSlots,
            EnginesUsed:         enginesUsed   ?? Array.Empty<string>(),
            EnginesFailed:       enginesFailed ?? Array.Empty<string>(),
            CompletedAtUtc:      completedAt ?? Now);

    // ─── Empty journal ──────────────────────────────────────────────────

    [Fact]
    public void Project_EmptyJournal_ReturnsEmptyPriors()
    {
        var priors = RenderOutcomeJournal.Project(Array.Empty<JobOutcomeRecord>(), Now);

        priors.TotalSampleCount.Should().Be(0);
        priors.ByIntent.Should().BeEmpty();
        priors.ByEngine.Should().BeEmpty();
        priors.GeneratedAtUtc.Should().Be(Now);
    }

    [Fact]
    public void For_UnseenIntent_ReturnsNeutralPrior()
    {
        var priors = RenderOutcomeJournal.Project(Array.Empty<JobOutcomeRecord>(), Now);
        var prior = priors.For(UserRenderIntent.Premium3D);

        prior.SampleCount.Should().Be(0);
        prior.SuccessRate.Should().Be(1.0);
        prior.EtaDriftFactor.Should().Be(1.0);
        prior.Confidence.Should().Be(0.0);
    }

    // ─── Per-intent rollups ─────────────────────────────────────────────

    [Fact]
    public void Project_GroupsByIntent_ComputesSuccessRate()
    {
        var records = new[]
        {
            Outcome(UserRenderIntent.SpiritualCalm, succeeded: true),
            Outcome(UserRenderIntent.SpiritualCalm, succeeded: true),
            Outcome(UserRenderIntent.SpiritualCalm, succeeded: false),
            Outcome(UserRenderIntent.Premium3D,     succeeded: true),
        };
        var priors = RenderOutcomeJournal.Project(records, Now);

        priors.For(UserRenderIntent.SpiritualCalm).SampleCount.Should().Be(3);
        priors.For(UserRenderIntent.SpiritualCalm).SuccessRate.Should().BeApproximately(2.0/3.0, 1e-9);
        priors.For(UserRenderIntent.Premium3D).SuccessRate.Should().Be(1.0);
    }

    [Fact]
    public void Project_EtaDriftFactor_AveragesActualOverPredicted()
    {
        // Three successful samples: 1.0×, 1.5×, 2.0×. Average drift = 1.5.
        var records = new[]
        {
            Outcome(UserRenderIntent.MythologicalEpic, true, predictedEtaMs: 100_000, actualWallTimeMs: 100_000),
            Outcome(UserRenderIntent.MythologicalEpic, true, predictedEtaMs: 100_000, actualWallTimeMs: 150_000),
            Outcome(UserRenderIntent.MythologicalEpic, true, predictedEtaMs: 100_000, actualWallTimeMs: 200_000),
        };
        var prior = RenderOutcomeJournal.Project(records, Now).For(UserRenderIntent.MythologicalEpic);
        prior.EtaDriftFactor.Should().BeApproximately(1.5, 1e-9);
    }

    [Fact]
    public void Project_FailedSamples_ExcludedFromDrift_IncludedInSuccessRate()
    {
        // 1 success at 1.5× drift, 1 failure (which would otherwise have been 10× = absurd).
        var records = new[]
        {
            Outcome(UserRenderIntent.HybridCinematic, true,  predictedEtaMs: 100_000, actualWallTimeMs: 150_000),
            Outcome(UserRenderIntent.HybridCinematic, false, predictedEtaMs: 100_000, actualWallTimeMs: 1_000_000),
        };
        var prior = RenderOutcomeJournal.Project(records, Now).For(UserRenderIntent.HybridCinematic);

        prior.SuccessRate.Should().Be(0.5);
        prior.EtaDriftFactor.Should().BeApproximately(1.5, 1e-9);
    }

    [Fact]
    public void Project_DriftClamped_AtCeiling_OutlierDoesNotPoison()
    {
        // One job took 100× predicted (e.g. infinite loop). Drift must clamp to 3×, not blow up.
        var records = new[]
        {
            Outcome(UserRenderIntent.NewsExplainer, true, predictedEtaMs: 1_000, actualWallTimeMs: 100_000),
            Outcome(UserRenderIntent.NewsExplainer, true, predictedEtaMs: 1_000, actualWallTimeMs: 1_000),
        };
        var prior = RenderOutcomeJournal.Project(records, Now).For(UserRenderIntent.NewsExplainer);

        // (clamp(100, 0.5, 3) + 1.0) / 2 = 2.0
        prior.EtaDriftFactor.Should().BeApproximately(2.0, 1e-9);
    }

    [Fact]
    public void Project_DriftClamped_AtFloor_OutlierDoesNotPoison()
    {
        // One ridiculously-cheap completion at 0.01× drift would otherwise pull mean below 0.5.
        var records = new[]
        {
            Outcome(UserRenderIntent.SlideshowFast, true, predictedEtaMs: 100_000, actualWallTimeMs: 1_000),
            Outcome(UserRenderIntent.SlideshowFast, true, predictedEtaMs: 100_000, actualWallTimeMs: 100_000),
        };
        var prior = RenderOutcomeJournal.Project(records, Now).For(UserRenderIntent.SlideshowFast);

        // (clamp(0.01, 0.5, 3) + 1.0) / 2 = 0.75
        prior.EtaDriftFactor.Should().BeApproximately(0.75, 1e-9);
    }

    [Fact]
    public void Project_ReuseHitRate_AggregatesAcrossJobs()
    {
        // Job 1: 3/4 reuse. Job 2: 2/4 reuse. Total = 5/8.
        var records = new[]
        {
            Outcome(UserRenderIntent.Parallax2_5D, true, reuseCount: 3, totalAssetSlots: 4),
            Outcome(UserRenderIntent.Parallax2_5D, true, reuseCount: 2, totalAssetSlots: 4),
        };
        var prior = RenderOutcomeJournal.Project(records, Now).For(UserRenderIntent.Parallax2_5D);
        prior.ReuseHitRate.Should().BeApproximately(5.0 / 8.0, 1e-9);
    }

    [Fact]
    public void Project_FallbackRate_AggregatesAcrossJobs()
    {
        var records = new[]
        {
            Outcome(UserRenderIntent.MythologicalEpic, true, sceneCount: 10, fallbackSceneCount: 3),
            Outcome(UserRenderIntent.MythologicalEpic, true, sceneCount: 10, fallbackSceneCount: 1),
        };
        var prior = RenderOutcomeJournal.Project(records, Now).For(UserRenderIntent.MythologicalEpic);
        prior.FallbackRate.Should().BeApproximately(4.0 / 20.0, 1e-9);
    }

    // ─── Confidence scaling ─────────────────────────────────────────────

    [Fact]
    public void Project_Confidence_ScalesLinearlyTo30Samples()
    {
        var fifteen = Enumerable.Range(0, 15)
            .Select(_ => Outcome(UserRenderIntent.Premium3D, true)).ToArray();
        RenderOutcomeJournal.Project(fifteen, Now)
            .For(UserRenderIntent.Premium3D).Confidence.Should().BeApproximately(0.5, 1e-9);

        var thirty = Enumerable.Range(0, 30)
            .Select(_ => Outcome(UserRenderIntent.Premium3D, true)).ToArray();
        RenderOutcomeJournal.Project(thirty, Now)
            .For(UserRenderIntent.Premium3D).Confidence.Should().Be(1.0);

        var hundred = Enumerable.Range(0, 100)
            .Select(_ => Outcome(UserRenderIntent.Premium3D, true)).ToArray();
        RenderOutcomeJournal.Project(hundred, Now)
            .For(UserRenderIntent.Premium3D).Confidence.Should().Be(1.0,
                because: "confidence is capped at 1.0");
    }

    // ─── Engine priors ───────────────────────────────────────────────────

    [Fact]
    public void Project_EnginePriors_TallyRunsAndFailures()
    {
        var records = new[]
        {
            Outcome(UserRenderIntent.Parallax2_5D, true, enginesUsed: new[] { "ffmpeg", "shotstack" }),
            Outcome(UserRenderIntent.Parallax2_5D, false, enginesUsed: new[] { "ffmpeg" },
                enginesFailed: new[] { "ffmpeg" }),
            Outcome(UserRenderIntent.Parallax2_5D, true, enginesUsed: new[] { "ffmpeg" }),
        };
        var priors = RenderOutcomeJournal.Project(records, Now);

        priors.ByEngine.Single(e => e.EngineId == "ffmpeg").RunCount.Should().Be(3);
        priors.ByEngine.Single(e => e.EngineId == "ffmpeg").FailureCount.Should().Be(1);
        priors.ByEngine.Single(e => e.EngineId == "shotstack").RunCount.Should().Be(1);
    }

    [Fact]
    public void Project_EngineUnhealthy_WhenFailureRate_AtOrAbove_20pct_AndEnoughSamples()
    {
        // 10 runs, 3 failures = 30% — unhealthy.
        var bad = Enumerable.Range(0, 10).Select(i =>
            Outcome(UserRenderIntent.Parallax2_5D, succeeded: i >= 3,
                enginesUsed: new[] { "wobbly" },
                enginesFailed: i < 3 ? new[] { "wobbly" } : null)).ToArray();

        var priors = RenderOutcomeJournal.Project(bad, Now);
        priors.ByEngine.Single().IsRecommendedHealthy.Should().BeFalse();
    }

    [Fact]
    public void Project_EngineHealthy_WhenSampleCount_BelowMinRuns()
    {
        // 4 runs, 4 failures = 100% — but below 5-run floor → still treated as healthy
        // (one bad afternoon shouldn't condemn an engine forever).
        var four = Enumerable.Range(0, 4).Select(_ =>
            Outcome(UserRenderIntent.Parallax2_5D, false,
                enginesUsed: new[] { "fresh" },
                enginesFailed: new[] { "fresh" })).ToArray();

        var priors = RenderOutcomeJournal.Project(four, Now);
        priors.ByEngine.Single().IsRecommendedHealthy.Should().BeTrue(
            because: "below the 5-run sample floor, give the engine the benefit of the doubt");
    }

    // ─── Lookback filter ─────────────────────────────────────────────────

    [Fact]
    public void Project_LookbackFilter_ExcludesOldRecords()
    {
        var stale = Outcome(UserRenderIntent.SpiritualCalm, true, completedAt: Now.AddDays(-90));
        var fresh = Outcome(UserRenderIntent.SpiritualCalm, true, completedAt: Now.AddDays(-3));

        var priors30 = RenderOutcomeJournal.Project(new[] { stale, fresh }, Now, TimeSpan.FromDays(30));
        priors30.TotalSampleCount.Should().Be(1);
        priors30.For(UserRenderIntent.SpiritualCalm).SampleCount.Should().Be(1);

        var priorsAll = RenderOutcomeJournal.Project(new[] { stale, fresh }, Now);
        priorsAll.TotalSampleCount.Should().Be(2);
    }

    // ─── Determinism + sort order ───────────────────────────────────────

    [Fact]
    public void Project_RepeatedCalls_AreByteIdentical()
    {
        var records = new[]
        {
            Outcome(UserRenderIntent.Parallax2_5D, true, enginesUsed: new[] { "ffmpeg" }),
            Outcome(UserRenderIntent.Premium3D,     true, enginesUsed: new[] { "blender" }),
        };
        var a = RenderOutcomeJournal.Project(records, Now);
        var b = RenderOutcomeJournal.Project(records, Now);

        a.ByIntent.Select(p => (p.Intent, p.SampleCount)).Should().Equal(
            b.ByIntent.Select(p => (p.Intent, p.SampleCount)));
        a.ByEngine.Select(p => p.EngineId).Should().Equal(b.ByEngine.Select(p => p.EngineId));
    }

    [Fact]
    public void Project_OutputSorted_ByIntentAscending_ByEngineOrdinal()
    {
        var records = new[]
        {
            Outcome(UserRenderIntent.Premium3D,     true, enginesUsed: new[] { "zzz" }),
            Outcome(UserRenderIntent.SlideshowFast, true, enginesUsed: new[] { "aaa" }),
            Outcome(UserRenderIntent.Parallax2_5D, true, enginesUsed: new[] { "mmm" }),
        };
        var priors = RenderOutcomeJournal.Project(records, Now);

        priors.ByIntent.Select(p => (int)p.Intent).Should().BeInAscendingOrder();
        priors.ByEngine.Select(p => p.EngineId).Should().BeInAscendingOrder();
    }

    // ─── Composition: BiasEta ────────────────────────────────────────────

    [Fact]
    public void BiasEta_ZeroConfidence_LeavesEstimateUnchanged()
    {
        var prior = RenderOutcomeJournal.NeutralPrior(UserRenderIntent.Parallax2_5D);
        var eta = new JobEtaEstimate(0, 0, 0, 0, P50Ms: 50_000, P90Ms: 70_000,
            Confidence: 0.8, IsRenderable: true, Breakdown: "—");

        var biased = prior.BiasEta(eta);
        biased.P50Ms.Should().Be(50_000);
        biased.P90Ms.Should().Be(70_000);
    }

    [Fact]
    public void BiasEta_FullConfidence_AppliesDriftFactorVerbatim()
    {
        // 30 samples, all 1.5× drift → confidence=1, drift=1.5 → P50 *= 1.5
        var records = Enumerable.Range(0, 30).Select(_ =>
            Outcome(UserRenderIntent.MythologicalEpic, true,
                predictedEtaMs: 100_000, actualWallTimeMs: 150_000)).ToArray();
        var prior = RenderOutcomeJournal.Project(records, Now).For(UserRenderIntent.MythologicalEpic);

        prior.Confidence.Should().Be(1.0);
        var eta = new JobEtaEstimate(0, 0, 0, 0, P50Ms: 100_000, P90Ms: 140_000,
            Confidence: 0.8, IsRenderable: true, Breakdown: "—");

        var biased = prior.BiasEta(eta);
        biased.P50Ms.Should().BeApproximately(150_000, 1e-6);
        biased.P90Ms.Should().BeApproximately(210_000, 1e-6);
    }

    [Fact]
    public void BiasEta_NonRenderable_LeavesEstimateUnchanged()
    {
        // Confidence=1, drift=2× — but the estimate is non-renderable so bias is a no-op.
        var prior = new IntentPrior(
            UserRenderIntent.Parallax2_5D, SampleCount: 30,
            SuccessRate: 1.0, EtaDriftFactor: 2.0, ReuseHitRate: 1.0,
            FallbackRate: 0.0, Confidence: 1.0);

        var eta = new JobEtaEstimate(0, 0, 0, 0, P50Ms: 0, P90Ms: 0,
            Confidence: 0, IsRenderable: false, Breakdown: "blocked");

        var biased = prior.BiasEta(eta);
        biased.IsRenderable.Should().BeFalse();
        biased.P50Ms.Should().Be(0);
    }

    // ─── Defensive ───────────────────────────────────────────────────────

    [Fact]
    public void Project_NullRecords_Throws() =>
        FluentActions.Invoking(() => RenderOutcomeJournal.Project(null!, Now))
            .Should().Throw<ArgumentNullException>();

    // ─── Capstone: full feedback loop ───────────────────────────────────

    [Fact]
    public void FullFeedbackLoop_PastJobs_BiasFutureEta()
    {
        // SCENARIO: Last 30 SpiritualCalm jobs all took 1.5× their predicted ETA.
        // Today, a new SpiritualCalm job's ETA should be biased upward to 1.5×.
        var history = Enumerable.Range(0, 30).Select(i =>
            Outcome(UserRenderIntent.SpiritualCalm, true,
                predictedEtaMs: 60_000, actualWallTimeMs: 90_000,
                enginesUsed: new[] { "ffmpeg-cinematic", "shotstack" },
                completedAt: Now.AddDays(-i))).ToArray();

        var priors = RenderOutcomeJournal.Project(history, Now, TimeSpan.FromDays(60));
        var spiritualPrior = priors.For(UserRenderIntent.SpiritualCalm);

        // Fresh ETA from the orchestrator for a new SpiritualCalm job:
        var freshEta = new JobEtaEstimate(
            AssetCostMs: 0, QueueCostMs: 0, BlenderCostMs: 0, RenderCostMs: 0,
            P50Ms: 60_000, P90Ms: 80_000,
            Confidence: 0.8, IsRenderable: true, Breakdown: "—");

        var biasedEta = spiritualPrior.BiasEta(freshEta);
        biasedEta.P50Ms.Should().BeApproximately(90_000, 1e-6,
            because: "30 jobs of evidence say SpiritualCalm runs 1.5× longer than predicted");

        // Engine health is also learned:
        priors.ByEngine.Should().Contain(e => e.EngineId == "ffmpeg-cinematic" && e.IsRecommendedHealthy);
        priors.ByEngine.Should().Contain(e => e.EngineId == "shotstack" && e.IsRecommendedHealthy);
    }
}
