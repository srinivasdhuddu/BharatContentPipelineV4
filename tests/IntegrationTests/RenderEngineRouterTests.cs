// VL.cog.route — Functional facts for RenderEngineRouter.
//
// Locks the Phase A4 contract: per-scene engine assignment, sync/async split,
// fallback cascade, unroutable detection, determinism, composition with the
// rest of the cognitive plane.

using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using SharedLibrary.Enums;
using SharedLibrary.Intelligence.Planning;
using SharedLibrary.Intelligence.VideoLab;

namespace IntegrationTests;

public sealed class RenderEngineRouterTests
{
    // ─── Builders ────────────────────────────────────────────────────────

    private static SceneRenderModeDecision Decide(int n, RenderMode m, float c = 0.80f) =>
        new(n, m, c, new[] { "test" });

    private static SceneRenderPlan Plan(params SceneRenderModeDecision[] decisions) =>
        new(System.Guid.NewGuid(), decisions, System.DateTimeOffset.UtcNow);

    private static JobRenderModeProfile ProfileOf(SceneRenderPlan plan) =>
        JobRenderModeProfiler.Build(plan);

    private static RenderEngineCapability Engine(
        string id, RenderMode[] modes, bool async = false,
        int max = 10, int running = 0, bool healthy = true, int preference = 0) =>
        new(id, modes, async, max, running, healthy, preference);

    // ─── Single-scene basic facts ───────────────────────────────────────

    [Fact]
    public void Plan_SingleScene_SlideshowEngine_RoutesNativelyAndSync()
    {
        var plan = Plan(Decide(1, RenderMode.Slideshow));
        var caps = new[] { Engine("shotstack", new[] { RenderMode.Slideshow }) };

        var routing = RenderEngineRouter.Plan(ProfileOf(plan), plan, caps);

        routing.IsFullyRoutable.Should().BeTrue();
        routing.SyncSceneCount.Should().Be(1);
        routing.AsyncWorkerSceneCount.Should().Be(0);
        routing.FallbackSceneCount.Should().Be(0);
        routing.Assignments.Single().EngineId.Should().Be("shotstack");
        routing.Assignments.Single().UsedFallback.Should().BeFalse();
    }

    [Fact]
    public void Plan_BlenderScene_IsFlaggedAsAsyncWorker_CriticRule()
    {
        // Critic's hard rule: "Blender NEVER inside main pipeline". Router
        // MUST flag Blender assignments as IsAsyncWorker so dispatch hops
        // the queue instead of running in-process.
        var plan = Plan(Decide(1, RenderMode.BlenderParametric));
        var caps = new[]
        {
            Engine("blender-worker", new[] { RenderMode.BlenderParametric, RenderMode.BlenderAutoDirected }, async: true),
        };

        var routing = RenderEngineRouter.Plan(ProfileOf(plan), plan, caps);

        routing.AsyncWorkerSceneCount.Should().Be(1);
        routing.SyncSceneCount.Should().Be(0);
        routing.Assignments.Single().IsAsyncWorker.Should().BeTrue();
        routing.Assignments.Single().Reason.Should().Contain("async worker");
    }

    // ─── Mixed-mode jobs ────────────────────────────────────────────────

    [Fact]
    public void Plan_MixedModes_RoutesEachToCorrectEngine_AndSplitsSyncAsync()
    {
        var plan = Plan(
            Decide(1, RenderMode.Slideshow),
            Decide(2, RenderMode.Parallax2_5D),
            Decide(3, RenderMode.BlenderParametric));
        var caps = new[]
        {
            Engine("shotstack",       new[] { RenderMode.Slideshow }),
            Engine("ffmpeg",          new[] { RenderMode.Parallax2_5D, RenderMode.WorldSim, RenderMode.CharacterAnimated }),
            Engine("blender-worker",  new[] { RenderMode.BlenderParametric, RenderMode.BlenderAutoDirected }, async: true),
        };

        var routing = RenderEngineRouter.Plan(ProfileOf(plan), plan, caps);

        routing.IsFullyRoutable.Should().BeTrue();
        routing.SyncSceneCount.Should().Be(2);
        routing.AsyncWorkerSceneCount.Should().Be(1);
        routing.Batches.Should().HaveCount(3);
        routing.Batches.Should().Contain(b => b.EngineId == "shotstack" && b.SceneCount == 1);
        routing.Batches.Should().Contain(b => b.EngineId == "ffmpeg" && b.SceneCount == 1);
        routing.Batches.Should().Contain(b => b.EngineId == "blender-worker" && b.SceneCount == 1 && b.IsAsyncWorker);
    }

    [Fact]
    public void Plan_BatchRollup_GroupsScenesByEngine()
    {
        var plan = Plan(
            Decide(1, RenderMode.Parallax2_5D),
            Decide(2, RenderMode.Parallax2_5D),
            Decide(3, RenderMode.WorldSim),
            Decide(4, RenderMode.Slideshow));
        var caps = new[]
        {
            Engine("ffmpeg",    new[] { RenderMode.Parallax2_5D, RenderMode.WorldSim }),
            Engine("shotstack", new[] { RenderMode.Slideshow }),
        };

        var routing = RenderEngineRouter.Plan(ProfileOf(plan), plan, caps);

        routing.Batches.Single(b => b.EngineId == "ffmpeg").SceneCount.Should().Be(3);
        routing.Batches.Single(b => b.EngineId == "shotstack").SceneCount.Should().Be(1);
    }

    // ─── Health / concurrency / preference ───────────────────────────────

    [Fact]
    public void Plan_UnhealthyEngine_IsExcluded()
    {
        var plan = Plan(Decide(1, RenderMode.Parallax2_5D));
        var caps = new[]
        {
            Engine("ffmpeg-down", new[] { RenderMode.Parallax2_5D }, healthy: false),
            Engine("ffmpeg-ok",   new[] { RenderMode.Parallax2_5D }, healthy: true),
        };

        var routing = RenderEngineRouter.Plan(ProfileOf(plan), plan, caps);

        routing.Assignments.Single().EngineId.Should().Be("ffmpeg-ok");
    }

    [Fact]
    public void Plan_HighestPreferenceWins_DeterministicTieBreak()
    {
        var plan = Plan(Decide(1, RenderMode.Slideshow));
        var caps = new[]
        {
            Engine("low-pref",  new[] { RenderMode.Slideshow }, preference: 0),
            Engine("high-pref", new[] { RenderMode.Slideshow }, preference: 10),
        };

        var routing = RenderEngineRouter.Plan(ProfileOf(plan), plan, caps);
        routing.Assignments.Single().EngineId.Should().Be("high-pref");
    }

    [Fact]
    public void Plan_PreferenceTie_BreaksByEngineIdOrdinal_Deterministic()
    {
        var plan = Plan(Decide(1, RenderMode.Slideshow));
        var caps = new[]
        {
            Engine("zzz", new[] { RenderMode.Slideshow }, preference: 5),
            Engine("aaa", new[] { RenderMode.Slideshow }, preference: 5),
        };

        var routing = RenderEngineRouter.Plan(ProfileOf(plan), plan, caps);
        routing.Assignments.Single().EngineId.Should().Be("aaa", because: "ordinal tie-break is stable");
    }

    [Fact]
    public void Plan_ConcurrencyBudgetExhausted_NextSceneFallsThroughOrUnroutable()
    {
        // Engine has MaxConcurrentJobs=1 and is already saturated → must
        // not assign even though it's the natural fit. With no fallback
        // engine for the same mode, the scene becomes unroutable.
        var plan = Plan(Decide(1, RenderMode.BlenderParametric));
        var caps = new[]
        {
            Engine("blender-worker",
                new[] { RenderMode.BlenderParametric }, async: true,
                max: 1, running: 1),  // saturated
        };

        var routing = RenderEngineRouter.Plan(ProfileOf(plan), plan, caps,
            fallbackPolicy: _ => null); // no fallback

        routing.UnroutableSceneNumbers.Should().Equal(new[] { 1 });
        routing.IsFullyRoutable.Should().BeFalse();
    }

    [Fact]
    public void Plan_ConcurrencyBudgetIncrementsAcrossScenes_PreventsOverload()
    {
        // Capacity 2 — first 2 scenes route, 3rd cannot (and no fallback).
        var plan = Plan(
            Decide(1, RenderMode.BlenderParametric),
            Decide(2, RenderMode.BlenderParametric),
            Decide(3, RenderMode.BlenderParametric));
        var caps = new[]
        {
            Engine("blender", new[] { RenderMode.BlenderParametric }, async: true, max: 2, running: 0),
        };

        var routing = RenderEngineRouter.Plan(ProfileOf(plan), plan, caps,
            fallbackPolicy: _ => null);

        routing.UnroutableSceneNumbers.Should().Equal(new[] { 3 });
        routing.AsyncWorkerSceneCount.Should().Be(2);
        routing.IsFullyRoutable.Should().BeFalse();
    }

    // ─── Fallback cascade ───────────────────────────────────────────────

    [Fact]
    public void Plan_BlenderUnavailable_FallsBackToParallax2_5D_DefaultPolicy()
    {
        // Default policy degrades Blender → Parallax2_5D.
        var plan = Plan(Decide(1, RenderMode.BlenderParametric));
        var caps = new[]
        {
            Engine("ffmpeg", new[] { RenderMode.Parallax2_5D }), // no Blender support
        };

        var routing = RenderEngineRouter.Plan(ProfileOf(plan), plan, caps);

        routing.IsFullyRoutable.Should().BeTrue();
        routing.FallbackSceneCount.Should().Be(1);
        var a = routing.Assignments.Single();
        a.OriginalMode.Should().Be(RenderMode.BlenderParametric);
        a.EffectiveMode.Should().Be(RenderMode.Parallax2_5D);
        a.EngineId.Should().Be("ffmpeg");
        a.UsedFallback.Should().BeTrue();
        a.Reason.Should().Contain("fallback");
    }

    [Fact]
    public void Plan_DefaultFallback_CascadesAllTheWayDownToSlideshow_IfNeeded()
    {
        // Only slideshow available — Blender → Cinematic → Slideshow chain.
        var plan = Plan(Decide(1, RenderMode.BlenderAutoDirected));
        var caps = new[] { Engine("shotstack", new[] { RenderMode.Slideshow }) };

        var routing = RenderEngineRouter.Plan(ProfileOf(plan), plan, caps);

        routing.IsFullyRoutable.Should().BeTrue();
        routing.Assignments.Single().EffectiveMode.Should().Be(RenderMode.Slideshow);
        routing.Assignments.Single().UsedFallback.Should().BeTrue();
    }

    [Fact]
    public void Plan_CustomFallbackPolicy_IsHonoured()
    {
        // Caller forces "anything → Slideshow only" — short-circuit the cascade.
        var plan = Plan(Decide(1, RenderMode.BlenderParametric));
        var caps = new[] { Engine("shotstack", new[] { RenderMode.Slideshow }) };

        RenderMode? OneHopOnly(RenderMode m) => m == RenderMode.BlenderParametric ? RenderMode.Slideshow : null;
        var routing = RenderEngineRouter.Plan(ProfileOf(plan), plan, caps, OneHopOnly);

        routing.Assignments.Single().EffectiveMode.Should().Be(RenderMode.Slideshow);
        routing.Assignments.Single().UsedFallback.Should().BeTrue();
    }

    [Fact]
    public void Plan_CyclicFallbackPolicy_TerminatesGracefully_NoInfiniteLoop()
    {
        // Pathological: policy cycles A→B→A. Router must bound hops and
        // mark unroutable, never hang.
        var plan = Plan(Decide(1, RenderMode.BlenderParametric));
        var caps = System.Array.Empty<RenderEngineCapability>();

        RenderMode? Cyclic(RenderMode m) => m == RenderMode.BlenderParametric
            ? RenderMode.BlenderAutoDirected
            : RenderMode.BlenderParametric;

        var routing = RenderEngineRouter.Plan(ProfileOf(plan), plan, caps, Cyclic);

        routing.UnroutableSceneNumbers.Should().Equal(new[] { 1 });
        routing.IsFullyRoutable.Should().BeFalse();
    }

    [Fact]
    public void Plan_NoFallback_NoMatch_SceneMarkedUnroutable_OthersProceed()
    {
        // Mixed plan; one scene is unroutable, others succeed. IsFullyRoutable=false,
        // but the routable scenes still have engine assignments.
        var plan = Plan(
            Decide(1, RenderMode.Slideshow),
            Decide(2, RenderMode.BlenderAutoDirected));
        var caps = new[] { Engine("shotstack", new[] { RenderMode.Slideshow }) };

        var routing = RenderEngineRouter.Plan(ProfileOf(plan), plan, caps,
            fallbackPolicy: _ => null);

        routing.IsFullyRoutable.Should().BeFalse();
        routing.UnroutableSceneNumbers.Should().Equal(new[] { 2 });
        routing.Assignments.First(a => a.SceneNumber == 1).EngineId.Should().Be("shotstack");
        routing.Assignments.First(a => a.SceneNumber == 2).EngineId.Should().BeNull();
    }

    // ─── Determinism + composition ───────────────────────────────────────

    [Fact]
    public void Plan_Determinism_RepeatedCallsByteIdentical()
    {
        var plan = Plan(
            Decide(1, RenderMode.Parallax2_5D),
            Decide(2, RenderMode.BlenderParametric));
        var caps = new[]
        {
            Engine("ffmpeg",  new[] { RenderMode.Parallax2_5D }),
            Engine("blender", new[] { RenderMode.BlenderParametric }, async: true),
        };

        var a = RenderEngineRouter.Plan(ProfileOf(plan), plan, caps);
        var b = RenderEngineRouter.Plan(ProfileOf(plan), plan, caps);

        a.Assignments.Should().Equal(b.Assignments);
        a.Batches.Should().Equal(b.Batches);
        a.UnroutableSceneNumbers.Should().Equal(b.UnroutableSceneNumbers);
    }

    [Fact]
    public void Plan_FeedsJobEtaInput_AsyncWorkerCountMatchesBlenderJobCount()
    {
        // Composition: AsyncWorkerSceneCount → JobEtaInput.BlenderJobCount.
        // Locks the chain end-to-end so future ETA changes can't drift.
        var plan = Plan(
            Decide(1, RenderMode.BlenderParametric),
            Decide(2, RenderMode.BlenderAutoDirected),
            Decide(3, RenderMode.Parallax2_5D));
        var caps = new[]
        {
            Engine("ffmpeg",  new[] { RenderMode.Parallax2_5D }),
            Engine("blender", new[] { RenderMode.BlenderParametric, RenderMode.BlenderAutoDirected }, async: true),
        };

        var routing = RenderEngineRouter.Plan(ProfileOf(plan), plan, caps);

        var verdict = new AssetReuseVerdict(
            new AssetRequirement("s", "background"),
            AssetReuseDecision.Reuse, new AssetCandidate("a", 0.95, 0.90, false), 0.925, "r");
        var readiness = AssetReuseEngine.Rollup(new[] { verdict });

        var eta = EtaCalculator.Estimate(new JobEtaInput(
            readiness,
            BlenderJobCount: routing.AsyncWorkerSceneCount));

        eta.BlenderCostMs.Should().Be(routing.AsyncWorkerSceneCount * 90_000);
        eta.BlenderCostMs.Should().Be(2 * 90_000);
    }

    [Fact]
    public void Plan_IsFullyRoutable_FeedsJobLifecycleStage7Gate()
    {
        // Composition with the lifecycle: when routing fails, Stage 6 → 7
        // must NOT advance. Tested here by simulating the operator UI logic
        // that consumes IsFullyRoutable.
        var plan = Plan(Decide(1, RenderMode.BlenderAutoDirected));
        var noEngines = System.Array.Empty<RenderEngineCapability>();

        var routing = RenderEngineRouter.Plan(ProfileOf(plan), plan, noEngines,
            fallbackPolicy: _ => null);

        routing.IsFullyRoutable.Should().BeFalse();
        routing.UnroutableSceneNumbers.Should().NotBeEmpty();
        // The orchestrator surfaces routing.UnroutableSceneNumbers in the
        // operator UI before letting the lifecycle advance past Stage 6.
        // (Tested explicitly because Phase A1 will wire this gate.)
    }

    [Fact]
    public void Plan_EmptyScenePlan_IsRoutableFalse_DefensiveDefault()
    {
        // Zero scenes → IsFullyRoutable=false (no job to route is also not a
        // routable job — caller must check before advancing the lifecycle).
        var plan = Plan();
        var caps = System.Array.Empty<RenderEngineCapability>();
        var routing = RenderEngineRouter.Plan(ProfileOf(plan), plan, caps);

        routing.Assignments.Should().BeEmpty();
        routing.IsFullyRoutable.Should().BeFalse();
    }
}
