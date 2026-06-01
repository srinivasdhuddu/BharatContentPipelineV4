// VL.cog.orchestrator — Functional facts for JobCognitiveOrchestrator (A1).
//
// Locks the wiring contract: one Run() call composes Profiler → Router →
// AssetPlanProjector → AssetReuseEngine → EtaCalculator → Lifecycle in the
// architecturally-mandated order, and the same inputs produce a byte-stable
// JobCognitivePlan. This is what the HTTP controller / message handler /
// saga all call into.

using System;
using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using SharedLibrary.Enums;
using SharedLibrary.Intelligence.Planning;
using SharedLibrary.Intelligence.VideoLab;

namespace IntegrationTests;

public sealed class JobCognitiveOrchestratorTests
{
    // ─── Builders ────────────────────────────────────────────────────────

    private static SceneRenderModeDecision Decide(int n, RenderMode m) =>
        new(n, m, 0.85f, new[] { "test" });

    private static SceneRenderPlan ModePlan(params SceneRenderModeDecision[] decisions) =>
        new(Guid.NewGuid(), decisions, DateTimeOffset.UtcNow);

    private static RenderEngineCapability Cap(string id, RenderMode[] modes, bool isAsync = false) =>
        new(id, modes, isAsync, 32, 0, true, 0);

    private static SceneAssetIntent Intent(int n,
        string[]? chars = null, string[]? props = null, string? bg = null,
        bool voice = false, bool bgm = false) =>
        new(n, chars ?? Array.Empty<string>(), props ?? Array.Empty<string>(), bg, voice, bgm);

    private static AssetCandidatePool PerfectPool() =>
        _ => new[] { new AssetCandidate("cand-perfect", 0.95, 0.90, false) };

    private static AssetCandidatePool EmptyPool() =>
        _ => Array.Empty<AssetCandidate>();

    private static JobCognitiveRequest BasicRequest(
        SceneRenderPlan plan, RenderEngineCapability[] caps,
        SceneAssetIntent[] intents, AssetCandidatePool pool,
        bool renderIRBuilt = false, string? renderArtifactKey = null,
        bool concatPlanReady = false, string? exportKey = null) =>
        new(JobId: Guid.NewGuid(),
            ScriptHash: "hash-abc123",
            ModePlan: plan,
            Capabilities: caps,
            SceneIntents: intents,
            CandidatePool: pool,
            FallbackPolicy: null,
            QueueDepth: 0,
            RenderIRBuilt: renderIRBuilt,
            RenderArtifactKey: renderArtifactKey,
            ConcatPlanReady: concatPlanReady,
            ExportArtifactKey: exportKey);

    // ─── Composition: every surface produced ─────────────────────────────

    [Fact]
    public void Run_ProducesAllFiveSurfaceOutputs()
    {
        var plan = ModePlan(Decide(1, RenderMode.Parallax2_5D));
        var caps = new[] { Cap("ffmpeg", new[] { RenderMode.Parallax2_5D }) };
        var intents = new[] { Intent(1, chars: new[] { "priest" }, voice: true) };

        var result = JobCognitiveOrchestrator.Run(BasicRequest(plan, caps, intents, PerfectPool()));

        result.Profile.Should().NotBeNull();
        result.Routing.Should().NotBeNull();
        result.AssetPlan.Should().NotBeNull();
        result.Readiness.Should().NotBeNull();
        result.Eta.Should().NotBeNull();
        result.LifecycleTrace.Should().NotBeEmpty();
    }

    // ─── Happy path: ready to render reaches Stage 5+ ────────────────────

    [Fact]
    public void Run_HappyPath_ReachesAssetsReadyAtMinimum()
    {
        var plan = ModePlan(
            Decide(1, RenderMode.Parallax2_5D),
            Decide(2, RenderMode.Parallax2_5D));
        var caps = new[] { Cap("ffmpeg", new[] { RenderMode.Parallax2_5D }) };
        var intents = new[]
        {
            Intent(1, chars: new[] { "priest" }, voice: true),
            Intent(2, chars: new[] { "priest" }, bg: "temple", voice: true),
        };

        var result = JobCognitiveOrchestrator.Run(BasicRequest(plan, caps, intents, PerfectPool()));

        result.IsReadyToRender.Should().BeTrue();
        result.Readiness.IsReadyToRender.Should().BeTrue();
        result.Routing.IsFullyRoutable.Should().BeTrue();
        // Without RenderIR / RenderArtifactKey set, we should be parked at AssetsReady.
        result.FinalStage.Should().Be(JobLifecycleStage.AssetsReady);
    }

    [Fact]
    public void Run_FullEvidence_ReachesExportReady()
    {
        var plan = ModePlan(Decide(1, RenderMode.Parallax2_5D));
        var caps = new[] { Cap("ffmpeg", new[] { RenderMode.Parallax2_5D }) };
        var intents = new[] { Intent(1, chars: new[] { "priest" }, voice: true) };

        var result = JobCognitiveOrchestrator.Run(BasicRequest(
            plan, caps, intents, PerfectPool(),
            renderIRBuilt: true,
            renderArtifactKey: "render-1",
            concatPlanReady: true,
            exportKey: "export-1"));

        result.FinalStage.Should().Be(JobLifecycleStage.ExportReady);
    }

    // ─── Hard rule: unroutable scene blocks readiness ───────────────────

    [Fact]
    public void Run_UnroutableScene_BlocksReadyToRender_EvenIfReuseClears()
    {
        // Blender mode + no Blender engine + custom no-fallback policy → unroutable.
        // Reuse engine still reports ready (because no requirements emitted)
        // but IsReadyToRender must be false because routing is incomplete.
        var plan = ModePlan(Decide(1, RenderMode.BlenderAutoDirected));
        var caps = new[] { Cap("ffmpeg", new[] { RenderMode.Parallax2_5D }) };
        var intents = new[] { Intent(1, chars: new[] { "demon" }) };

        var request = BasicRequest(plan, caps, intents, PerfectPool()) with
        {
            FallbackPolicy = _ => null,
        };

        var result = JobCognitiveOrchestrator.Run(request);

        result.Routing.IsFullyRoutable.Should().BeFalse();
        result.IsReadyToRender.Should().BeFalse();
    }

    // ─── Hard rule: empty candidate pool → Regenerate → not ready ────────

    [Fact]
    public void Run_EmptyCandidatePool_ProducesRegenerateVerdicts_NotReady()
    {
        var plan = ModePlan(Decide(1, RenderMode.Parallax2_5D));
        var caps = new[] { Cap("ffmpeg", new[] { RenderMode.Parallax2_5D }) };
        var intents = new[] { Intent(1, chars: new[] { "priest" }, voice: true) };

        var result = JobCognitiveOrchestrator.Run(
            BasicRequest(plan, caps, intents, EmptyPool()));

        result.Verdicts.Should().OnlyContain(v => v.Decision == AssetReuseDecision.Regenerate);
        result.Readiness.IsReadyToRender.Should().BeFalse();
        result.IsReadyToRender.Should().BeFalse();
        // Lifecycle must NOT advance past AssetsInFlight.
        result.FinalStage.Should().BeOneOf(
            JobLifecycleStage.AssetsPlanned,
            JobLifecycleStage.AssetsInFlight);
    }

    // ─── Critic's cost-guard rule: no waste on unroutable scenes ─────────

    [Fact]
    public void Run_UnroutableSceneSkipped_DoesNotEmitAssetsForThatScene()
    {
        var plan = ModePlan(
            Decide(1, RenderMode.Parallax2_5D),
            Decide(2, RenderMode.BlenderAutoDirected)); // unroutable
        var caps = new[] { Cap("ffmpeg", new[] { RenderMode.Parallax2_5D }) };
        var intents = new[]
        {
            Intent(1, chars: new[] { "priest" }, voice: true),
            Intent(2, chars: new[] { "demon" }, bg: "underworld"), // would-be expensive
        };

        var request = BasicRequest(plan, caps, intents, PerfectPool()) with
        {
            FallbackPolicy = _ => null,
        };

        var result = JobCognitiveOrchestrator.Run(request);

        result.AssetPlan.Bindings.Should().OnlyContain(b => b.SceneNumbers.All(n => n == 1));
        result.AssetPlan.Model3DCount.Should().Be(0);
        result.AssetPlan.SkippedSceneNumbers.Should().Equal(new[] { 2 });
    }

    // ─── ETA composition: routing.AsyncWorkerSceneCount → BlenderJobCount ─

    [Fact]
    public void Run_BlenderScenes_FlowIntoEtaBlenderCost()
    {
        var plan = ModePlan(
            Decide(1, RenderMode.BlenderParametric),
            Decide(2, RenderMode.BlenderAutoDirected),
            Decide(3, RenderMode.Parallax2_5D));
        var caps = new[]
        {
            Cap("ffmpeg",  new[] { RenderMode.Parallax2_5D }),
            Cap("blender", new[] { RenderMode.BlenderParametric, RenderMode.BlenderAutoDirected }, isAsync: true),
        };
        var intents = new[]
        {
            Intent(1, chars: new[] { "warrior" }, voice: true),
            Intent(2, chars: new[] { "warrior" }, voice: true),
            Intent(3, chars: new[] { "host" }, voice: true),
        };

        var result = JobCognitiveOrchestrator.Run(BasicRequest(plan, caps, intents, PerfectPool()));

        result.Routing.AsyncWorkerSceneCount.Should().Be(2);
        result.Eta.BlenderCostMs.Should().Be(2 * 90_000);
    }

    // ─── Determinism (replayability) ─────────────────────────────────────

    [Fact]
    public void Run_Determinism_RepeatedCallsProduceEquivalentPlans()
    {
        var plan = ModePlan(
            Decide(1, RenderMode.Parallax2_5D),
            Decide(2, RenderMode.BlenderParametric));
        var caps = new[]
        {
            Cap("ffmpeg",  new[] { RenderMode.Parallax2_5D }),
            Cap("blender", new[] { RenderMode.BlenderParametric }, isAsync: true),
        };
        var intents = new[]
        {
            Intent(1, chars: new[] { "priest" }, voice: true),
            Intent(2, chars: new[] { "warrior" }, voice: true),
        };

        var jobId = Guid.NewGuid();
        var req = BasicRequest(plan, caps, intents, PerfectPool()) with { JobId = jobId };

        var a = JobCognitiveOrchestrator.Run(req);
        var b = JobCognitiveOrchestrator.Run(req);

        a.IsReadyToRender.Should().Be(b.IsReadyToRender);
        a.FinalStage.Should().Be(b.FinalStage);
        a.Eta.P50Ms.Should().Be(b.Eta.P50Ms);
        a.AssetPlan.Bindings.Select(x => x.SlotId).Should().Equal(b.AssetPlan.Bindings.Select(x => x.SlotId));
        a.Routing.Assignments.Select(x => (x.SceneNumber, x.EngineId, x.EffectiveMode))
            .Should().Equal(b.Routing.Assignments.Select(x => (x.SceneNumber, x.EngineId, x.EffectiveMode)));
    }

    // ─── Lifecycle ordering enforced ─────────────────────────────────────

    [Fact]
    public void Run_LifecycleAdvancesInOrder_NoStageSkipped()
    {
        var plan = ModePlan(Decide(1, RenderMode.Parallax2_5D));
        var caps = new[] { Cap("ffmpeg", new[] { RenderMode.Parallax2_5D }) };
        var intents = new[] { Intent(1, chars: new[] { "priest" }, voice: true) };

        var result = JobCognitiveOrchestrator.Run(BasicRequest(
            plan, caps, intents, PerfectPool(),
            renderIRBuilt: true,
            renderArtifactKey: "r-1",
            concatPlanReady: true,
            exportKey: "e-1"));

        // Trace from Created → ExportReady should visit each stage in order.
        var stages = result.LifecycleTrace
            .Where(t => t.DidAdvance)
            .Select(t => (int)t.To)
            .ToArray();

        stages.Should().BeInAscendingOrder();
        stages.Should().Contain((int)JobLifecycleStage.ScriptLocked);
        stages.Should().Contain((int)JobLifecycleStage.RenderModePlanned);
        stages.Should().Contain((int)JobLifecycleStage.AssetsPlanned);
        stages.Should().Contain((int)JobLifecycleStage.AssetsReady);
        stages.Should().Contain((int)JobLifecycleStage.RenderIRBuilt);
        stages.Should().Contain((int)JobLifecycleStage.ExportReady);
    }

    // ─── Defensive ───────────────────────────────────────────────────────

    [Fact]
    public void Run_NullRequest_Throws() =>
        FluentActions.Invoking(() => JobCognitiveOrchestrator.Run(null!))
            .Should().Throw<ArgumentNullException>();

    [Fact]
    public void Run_BlankScriptHash_Throws()
    {
        var plan = ModePlan(Decide(1, RenderMode.Parallax2_5D));
        var caps = new[] { Cap("ffmpeg", new[] { RenderMode.Parallax2_5D }) };
        var req = BasicRequest(plan, caps, Array.Empty<SceneAssetIntent>(), PerfectPool())
            with { ScriptHash = "   " };

        FluentActions.Invoking(() => JobCognitiveOrchestrator.Run(req))
            .Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Run_NullCandidatesFromPool_TreatedAsEmpty_NoCrash()
    {
        // Defensive: a misbehaving pool returning null must not blow up
        // the orchestrator. It should be treated as "no candidates" →
        // Regenerate verdict.
        var plan = ModePlan(Decide(1, RenderMode.Parallax2_5D));
        var caps = new[] { Cap("ffmpeg", new[] { RenderMode.Parallax2_5D }) };
        var intents = new[] { Intent(1, chars: new[] { "priest" }) };

        AssetCandidatePool nullPool = _ => null!;
        var result = JobCognitiveOrchestrator.Run(BasicRequest(plan, caps, intents, nullPool));

        result.Verdicts.Should().OnlyContain(v => v.Decision == AssetReuseDecision.Regenerate);
    }

    // ─── Capstone: critic's hard rule end-to-end ────────────────────────

    [Fact]
    public void Run_CapstoneCriticHardRule_AssetsNotReady_RenderingDoesNotStart()
    {
        // The architecture review's central rule:
        //   "If assets not ready → rendering WILL NOT start."
        // Even if the caller falsely claims RenderIRBuilt and supplies a
        // RenderArtifactKey, the lifecycle must refuse to advance past
        // AssetsInFlight when Readiness gate fails.
        var plan = ModePlan(Decide(1, RenderMode.Parallax2_5D));
        var caps = new[] { Cap("ffmpeg", new[] { RenderMode.Parallax2_5D }) };
        var intents = new[] { Intent(1, chars: new[] { "priest" }) };

        var result = JobCognitiveOrchestrator.Run(BasicRequest(
            plan, caps, intents, EmptyPool(),
            renderIRBuilt: true,            // claimed but invalid
            renderArtifactKey: "r-1",       // claimed but invalid
            concatPlanReady: true,
            exportKey: "e-1"));

        result.IsReadyToRender.Should().BeFalse();
        ((int)result.FinalStage).Should().BeLessThan((int)JobLifecycleStage.AssetsReady);
    }
}
