// VL.cog.orchestrator — Phase F (Loop Closure) facts.
//
// Locks the consumption side of the learning loop: the orchestrator now
// receives RenderOutcomePriors + UserRenderIntent and (a) demotes engines
// the journal flagged unhealthy, (b) biases the ETA by the intent's drift
// factor. When EITHER input is null, the system runs cold (no learning).

using System;
using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using SharedLibrary.Enums;
using SharedLibrary.Intelligence.Planning;
using SharedLibrary.Intelligence.VideoLab;

namespace IntegrationTests;

public sealed class JobCognitiveOrchestrator_PhaseF_LoopClosureTests
{
    private static readonly DateTimeOffset Now = new(2026, 4, 26, 0, 0, 0, TimeSpan.Zero);
    private static readonly Guid JobId = Guid.Parse("4f4f4f4f-0000-0000-0000-00000000000F");

    // ─── Builders ────────────────────────────────────────────────────────

    private static SceneRenderPlan SimpleSlideshowPlan() => new(
        JobId: JobId,
        Decisions: new[]
        {
            new SceneRenderModeDecision(1, RenderMode.Slideshow,    0.9f, new[] { "narration" }),
            new SceneRenderModeDecision(2, RenderMode.Parallax2_5D, 0.9f, new[] { "verse" }),
        },
        PlannedAtUtc: Now);

    private static IReadOnlyList<RenderEngineCapability> Caps(
        bool ffmpegHealthy = true,
        bool shotstackHealthy = true) => new[]
    {
        new RenderEngineCapability("ffmpeg-cinematic",
            new[] { RenderMode.Parallax2_5D, RenderMode.Slideshow },
            IsAsyncWorker: false, MaxConcurrentJobs: 4,
            RunningJobCount: 0, IsHealthy: ffmpegHealthy, Preference: 10),
        new RenderEngineCapability("shotstack",
            new[] { RenderMode.Slideshow },
            IsAsyncWorker: false, MaxConcurrentJobs: 4,
            RunningJobCount: 0, IsHealthy: shotstackHealthy, Preference: 5),
    };

    private static IReadOnlyList<SceneAssetIntent> Intents() => new[]
    {
        new SceneAssetIntent(1, new[] { "narrator" }, Array.Empty<string>(),
            BackgroundId: "bg-1", NeedsVoice: true, NeedsBgm: true),
        new SceneAssetIntent(2, new[] { "narrator" }, Array.Empty<string>(),
            BackgroundId: "bg-2", NeedsVoice: true, NeedsBgm: false),
    };

    private static AssetCandidatePool EmptyPool() => _ => Array.Empty<AssetCandidate>();

    private static JobCognitiveRequest Request(
        RenderOutcomePriors? priors = null,
        UserRenderIntent? intent = null,
        IReadOnlyList<RenderEngineCapability>? caps = null) =>
        new(
            JobId:        JobId,
            ScriptHash:   "sha256:phase-f",
            ModePlan:     SimpleSlideshowPlan(),
            Capabilities: caps ?? Caps(),
            SceneIntents: Intents(),
            CandidatePool: EmptyPool(),
            Priors:       priors,
            Intent:       intent);

    private static JobOutcomeRecord Outcome(
        UserRenderIntent intent,
        bool succeeded,
        long predictedEtaMs = 60_000,
        long actualWallTimeMs = 60_000,
        string[]? enginesUsed = null,
        string[]? enginesFailed = null) =>
        new(
            JobId: Guid.NewGuid(),
            Intent: intent,
            FinalStage: succeeded ? JobLifecycleStage.ExportReady : JobLifecycleStage.AssetsInFlight,
            Succeeded: succeeded,
            PredictedEtaMs: predictedEtaMs,
            ActualWallTimeMs: actualWallTimeMs,
            TotalSceneCount: 4, BlenderSceneCount: 0, FallbackSceneCount: 0,
            ReuseCount: 4, RegenerateCount: 0, TotalAssetSlots: 4,
            EnginesUsed: enginesUsed ?? Array.Empty<string>(),
            EnginesFailed: enginesFailed ?? Array.Empty<string>(),
            CompletedAtUtc: Now);

    // ─── Cold-start path (no priors / no intent) ────────────────────────

    [Fact]
    public void ColdStart_NoPriorsNoIntent_AdjustmentsAreNone()
    {
        var plan = JobCognitiveOrchestrator.Run(Request());

        plan.LearnedAdjustments.LearningWasApplied.Should().BeFalse();
        plan.LearnedAdjustments.EnginesDemoted.Should().BeEmpty();
        plan.LearnedAdjustments.EtaConfidence.Should().Be(0.0);
        plan.LearnedAdjustments.EtaDriftFactor.Should().Be(1.0);
    }

    [Fact]
    public void ColdStart_PriorsButNoIntent_EtaIsRaw()
    {
        var priors = RenderOutcomeJournal.Project(Array.Empty<JobOutcomeRecord>(), Now);
        var coldPlan = JobCognitiveOrchestrator.Run(Request());
        var primedPlan = JobCognitiveOrchestrator.Run(Request(priors: priors, intent: null));

        primedPlan.Eta.P50Ms.Should().Be(coldPlan.Eta.P50Ms);
        primedPlan.LearnedAdjustments.LearningWasApplied.Should().BeFalse();
    }

    [Fact]
    public void ColdStart_IntentButNoPriors_EtaIsRaw()
    {
        var coldPlan = JobCognitiveOrchestrator.Run(Request());
        var primedPlan = JobCognitiveOrchestrator.Run(
            Request(priors: null, intent: UserRenderIntent.SpiritualCalm));

        primedPlan.Eta.P50Ms.Should().Be(coldPlan.Eta.P50Ms);
        primedPlan.LearnedAdjustments.LearningWasApplied.Should().BeFalse();
    }

    // ─── Loop closed: ETA bias ──────────────────────────────────────────

    [Fact]
    public void LoopClosed_30Samples_15xDrift_EtaIsBiased15x()
    {
        // 30 successful SpiritualCalm samples at 1.5× drift → confidence=1.0,
        // drift=1.5 → ETA's P50 multiplied by 1.5.
        var history = Enumerable.Range(0, 30).Select(_ =>
            Outcome(UserRenderIntent.SpiritualCalm, true,
                predictedEtaMs: 60_000, actualWallTimeMs: 90_000)).ToArray();
        var priors = RenderOutcomeJournal.Project(history, Now);

        var cold = JobCognitiveOrchestrator.Run(Request());
        var primed = JobCognitiveOrchestrator.Run(
            Request(priors: priors, intent: UserRenderIntent.SpiritualCalm));

        primed.LearnedAdjustments.LearningWasApplied.Should().BeTrue();
        primed.LearnedAdjustments.EtaConfidence.Should().Be(1.0);
        primed.LearnedAdjustments.EtaDriftFactor.Should().BeApproximately(1.5, 1e-9);
        primed.LearnedAdjustments.PreBiasP50Ms.Should().Be(cold.Eta.P50Ms);
        primed.LearnedAdjustments.PostBiasP50Ms.Should().BeApproximately(cold.Eta.P50Ms * 1.5, 1e-6);
        primed.Eta.P50Ms.Should().BeApproximately(cold.Eta.P50Ms * 1.5, 1e-6);
    }

    [Fact]
    public void LoopClosed_DifferentIntent_NoBiasApplied()
    {
        // History is for SpiritualCalm only — a Premium3D job sees neutral prior.
        var history = Enumerable.Range(0, 30).Select(_ =>
            Outcome(UserRenderIntent.SpiritualCalm, true,
                predictedEtaMs: 60_000, actualWallTimeMs: 180_000)).ToArray();
        var priors = RenderOutcomeJournal.Project(history, Now);

        var cold = JobCognitiveOrchestrator.Run(Request());
        var primed = JobCognitiveOrchestrator.Run(
            Request(priors: priors, intent: UserRenderIntent.Premium3D));

        primed.Eta.P50Ms.Should().Be(cold.Eta.P50Ms,
            because: "Premium3D has zero samples → confidence=0 → bias is a no-op");
    }

    // ─── Loop closed: Engine health filter ──────────────────────────────

    [Fact]
    public void LoopClosed_EngineUnhealthy_RouterDemotesIt()
    {
        // 10 ffmpeg runs, 5 failed = 50% failure rate ≥ 20% AND ≥ 5 runs ⇒ unhealthy.
        var bad = Enumerable.Range(0, 10).Select(i =>
            Outcome(UserRenderIntent.SpiritualCalm, succeeded: i >= 5,
                enginesUsed: new[] { "ffmpeg-cinematic" },
                enginesFailed: i < 5 ? new[] { "ffmpeg-cinematic" } : null)).ToArray();
        var priors = RenderOutcomeJournal.Project(bad, Now);

        var primed = JobCognitiveOrchestrator.Run(
            Request(priors: priors, intent: UserRenderIntent.SpiritualCalm));

        primed.LearnedAdjustments.EnginesDemoted.Should().Contain("ffmpeg-cinematic");
        primed.LearnedAdjustments.LearningWasApplied.Should().BeTrue();
        // Scene 1 is Slideshow → routes to shotstack (the only healthy fallback).
        primed.Routing.Assignments.Single(a => a.SceneNumber == 1)
            .EngineId.Should().Be("shotstack");
        // Scene 2 is Parallax2_5D → only ffmpeg supports it; it was demoted →
        // the fallback policy (or unroutable mark) takes over.
        primed.Routing.Assignments.Single(a => a.SceneNumber == 2)
            .EngineId.Should().NotBe("ffmpeg-cinematic");
    }

    [Fact]
    public void LoopClosed_AllEnginesUnhealthy_CostGuardKeepsRoster()
    {
        // All engines failing — but if we demoted them all the job couldn't render.
        // Cost guard: keep the original roster (a degraded engine beats no engine).
        var allFailed = Enumerable.Range(0, 10).SelectMany(i => new[]
        {
            Outcome(UserRenderIntent.SpiritualCalm, succeeded: false,
                enginesUsed: new[] { "ffmpeg-cinematic" },
                enginesFailed: new[] { "ffmpeg-cinematic" }),
            Outcome(UserRenderIntent.SpiritualCalm, succeeded: false,
                enginesUsed: new[] { "shotstack" },
                enginesFailed: new[] { "shotstack" }),
        }).ToArray();
        var priors = RenderOutcomeJournal.Project(allFailed, Now);

        var primed = JobCognitiveOrchestrator.Run(
            Request(priors: priors, intent: UserRenderIntent.SpiritualCalm));

        primed.LearnedAdjustments.EnginesDemoted.Should().BeEmpty(
            because: "cost-guard refuses to zero out the roster — degraded beats nothing");
        primed.Routing.IsFullyRoutable.Should().BeTrue();
    }

    [Fact]
    public void LoopClosed_HealthyEngines_NoDemotion()
    {
        var good = Enumerable.Range(0, 30).Select(_ =>
            Outcome(UserRenderIntent.SpiritualCalm, true,
                enginesUsed: new[] { "ffmpeg-cinematic", "shotstack" })).ToArray();
        var priors = RenderOutcomeJournal.Project(good, Now);

        var primed = JobCognitiveOrchestrator.Run(
            Request(priors: priors, intent: UserRenderIntent.SpiritualCalm));

        primed.LearnedAdjustments.EnginesDemoted.Should().BeEmpty();
    }

    // ─── Determinism / cold-start parity ────────────────────────────────

    [Fact]
    public void NeutralPriors_ProduceSameEta_AsColdStart()
    {
        // Empty journal → neutral defaults. The system must behave EXACTLY like
        // cold-start (no priors). This is the regression-safety property.
        var neutral = RenderOutcomeJournal.Project(Array.Empty<JobOutcomeRecord>(), Now);

        var cold = JobCognitiveOrchestrator.Run(Request());
        var primed = JobCognitiveOrchestrator.Run(
            Request(priors: neutral, intent: UserRenderIntent.SpiritualCalm));

        primed.Eta.P50Ms.Should().Be(cold.Eta.P50Ms);
        primed.Eta.P90Ms.Should().Be(cold.Eta.P90Ms);
        primed.Routing.Assignments.Select(a => a.EngineId).Should().Equal(
            cold.Routing.Assignments.Select(a => a.EngineId));
    }

    [Fact]
    public void Determinism_RepeatedRuns_ByteIdenticalLearnedAdjustments()
    {
        var history = Enumerable.Range(0, 30).Select(_ =>
            Outcome(UserRenderIntent.SpiritualCalm, true,
                predictedEtaMs: 60_000, actualWallTimeMs: 90_000,
                enginesUsed: new[] { "ffmpeg-cinematic" })).ToArray();
        var priors = RenderOutcomeJournal.Project(history, Now);

        var a = JobCognitiveOrchestrator.Run(Request(priors: priors, intent: UserRenderIntent.SpiritualCalm));
        var b = JobCognitiveOrchestrator.Run(Request(priors: priors, intent: UserRenderIntent.SpiritualCalm));

        a.LearnedAdjustments.Should().Be(b.LearnedAdjustments);
        a.Eta.P50Ms.Should().Be(b.Eta.P50Ms);
    }

    // ─── Capstone: the loop genuinely improves user-facing outcomes ────

    [Fact]
    public void Capstone_LearningLoop_TightensEtaPrediction()
    {
        // SCENARIO: the system previously promised users 60s but consistently
        // delivered in 90s. After 30 samples of evidence, the next user is
        // promised 90s — matching reality.
        var history = Enumerable.Range(0, 30).Select(_ =>
            Outcome(UserRenderIntent.SpiritualCalm, true,
                predictedEtaMs: 60_000, actualWallTimeMs: 90_000)).ToArray();
        var priors = RenderOutcomeJournal.Project(history, Now);

        var cold = JobCognitiveOrchestrator.Run(Request());
        var learned = JobCognitiveOrchestrator.Run(
            Request(priors: priors, intent: UserRenderIntent.SpiritualCalm));

        // Cold: promises whatever EtaCalculator computes (call it X).
        // Learned: promises 1.5 × X — closer to actual wall time.
        learned.Eta.P50Ms.Should().BeGreaterThan(cold.Eta.P50Ms,
            because: "the system has learned this intent runs hot and warns the user");
        learned.LearnedAdjustments.LearningWasApplied.Should().BeTrue();
        learned.IsReadyToRender.Should().Be(cold.IsReadyToRender,
            because: "learning bias never affects the readiness gate");
    }
}
