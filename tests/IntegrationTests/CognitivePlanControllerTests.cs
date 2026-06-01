// VL.cog.http — A1.5 functional facts for CognitivePlanController.
//
// Tests the controller as a plain class (no TestServer / no live host).
// The controller is intentionally a thin pure-projection shim, so direct
// invocation gives full coverage without docker-compose scaffolding.

using System;
using System.Collections.Generic;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using OrchestratorService.Controllers;

namespace IntegrationTests;

public sealed class CognitivePlanControllerTests
{
    private static CognitivePlanController NewController() =>
        new(NullLogger<CognitivePlanController>.Instance);

    private static CognitivePlanRequest BasicRequest(
        string intent = "SpiritualCalm",
        IReadOnlyDictionary<string, IReadOnlyList<AssetCandidateDto>>? candidates = null) =>
        new(
            ScriptHash: "h-abc",
            UserIntent: intent,
            SceneHints: new[]
            {
                new SceneHintDto(1),
                new SceneHintDto(2, IsVerse: true),
                new SceneHintDto(3, IsHero: true),
            },
            SceneAssetIntents: new[]
            {
                new SceneAssetIntentDto(1, CharacterIds: new[] { "priest" }, BackgroundId: "temple", NeedsVoice: true),
                new SceneAssetIntentDto(2, BackgroundId: "scroll", NeedsBgm: true),
                new SceneAssetIntentDto(3, CharacterIds: new[] { "priest" }, BackgroundId: "temple", NeedsVoice: true),
            },
            CandidateScores: candidates);

    private static IReadOnlyDictionary<string, IReadOnlyList<AssetCandidateDto>> PerfectScores()
    {
        // The controller routes any unmatched slot to "no candidates" → Regenerate,
        // so we accept the non-determinism on slot ids by returning a permissive
        // dictionary keyed by every plausible slot id we generate. Cleanest: swap
        // to wildcards via a custom dictionary.
        return new WildcardCandidateMap();
    }

    private sealed class WildcardCandidateMap : IReadOnlyDictionary<string, IReadOnlyList<AssetCandidateDto>>
    {
        private static readonly IReadOnlyList<AssetCandidateDto> Perfect =
            new[] { new AssetCandidateDto("a-perfect", 0.95, 0.90, false) };

        public IReadOnlyList<AssetCandidateDto> this[string key] => Perfect;
        public IEnumerable<string> Keys => Array.Empty<string>();
        public IEnumerable<IReadOnlyList<AssetCandidateDto>> Values => Array.Empty<IReadOnlyList<AssetCandidateDto>>();
        public int Count => 0;
        public bool ContainsKey(string key) => true;
        public bool TryGetValue(string key, out IReadOnlyList<AssetCandidateDto> value)
        {
            value = Perfect;
            return true;
        }
        public IEnumerator<KeyValuePair<string, IReadOnlyList<AssetCandidateDto>>> GetEnumerator() =>
            ((IEnumerable<KeyValuePair<string, IReadOnlyList<AssetCandidateDto>>>)Array.Empty<KeyValuePair<string, IReadOnlyList<AssetCandidateDto>>>()).GetEnumerator();
        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
    }

    // ─── GET /api/cognitive/intents ─────────────────────────────────────

    [Fact]
    public void ListIntents_ReturnsAllUserFacingChoices_NoAuto()
    {
        var result = NewController().ListIntents();
        var ok = result.Result.Should().BeOfType<OkObjectResult>().Subject;
        var list = ok.Value.Should().BeAssignableTo<IReadOnlyList<IntentDescriptor>>().Subject;

        list.Should().HaveCountGreaterThan(0);
        list.Should().Contain(d => d.Id == "SpiritualCalm");
        list.Should().Contain(d => d.Id == "Premium3D");
        list.Should().Contain(d => d.Id == "SlideshowFast");
        list.Should().NotContain(d => d.Id == "Auto",
            because: "Auto is handled by the ML.NET planner upstream, not by this endpoint.");
    }

    // ─── GET /api/cognitive/engines ─────────────────────────────────────

    [Fact]
    public void ListEngines_IncludesProductionRoster_BlenderIsAsync()
    {
        var result = NewController().ListEngines();
        var ok = result.Result.Should().BeOfType<OkObjectResult>().Subject;
        var engines = ok.Value.Should().BeAssignableTo<IReadOnlyList<EngineCapabilityDto>>().Subject;

        engines.Should().Contain(e => e.EngineId == "ffmpeg-cinematic");
        engines.Should().Contain(e => e.EngineId == "shotstack");
        engines.Single(e => e.EngineId == "blender-worker").IsAsyncWorker.Should().BeTrue(
            because: "Critic's hard rule: Blender is always an async worker.");
    }

    // ─── POST /api/cognitive/plan happy path ─────────────────────────────

    [Fact]
    public void Plan_HappyPath_ReturnsReadyPlan_WithProperRoutingAndMediaForms()
    {
        var result = NewController().Plan(BasicRequest(candidates: PerfectScores())).GetAwaiter().GetResult();
        var ok = result.Result.Should().BeOfType<OkObjectResult>().Subject;
        var resp = ok.Value.Should().BeOfType<CognitivePlanResponse>().Subject;

        resp.IsReadyToRender.Should().BeTrue();
        resp.Intent.Should().Be("SpiritualCalm");
        resp.Routing.IsFullyRoutable.Should().BeTrue();

        // Verse scene → Slideshow → shotstack
        resp.SceneAssignments.Single(s => s.SceneNumber == 2).EngineId.Should().Be("shotstack");
        // Hero / narrative scenes → Parallax2_5D → ffmpeg-cinematic
        resp.SceneAssignments.Single(s => s.SceneNumber == 1).EngineId.Should().Be("ffmpeg-cinematic");
        resp.SceneAssignments.Single(s => s.SceneNumber == 3).EngineId.Should().Be("ffmpeg-cinematic");

        // The asset plan must mix StaticImage (for the verse scene) and Image (for narrative).
        resp.AssetPlan.StaticImageCount.Should().BeGreaterThan(0);
        resp.AssetPlan.Image2DCount.Should().BeGreaterThan(0);
        resp.AssetPlan.Model3DCount.Should().Be(0);
    }

    // ─── Empty candidate pool → Regenerate → not ready ──────────────────

    [Fact]
    public void Plan_NoCandidates_ProducesRegenerateVerdicts_NotReady()
    {
        var result = NewController().Plan(BasicRequest(candidates: null)).GetAwaiter().GetResult();
        var ok = result.Result.Should().BeOfType<OkObjectResult>().Subject;
        var resp = ok.Value.Should().BeOfType<CognitivePlanResponse>().Subject;

        resp.IsReadyToRender.Should().BeFalse();
        resp.Readiness.RegenerateCount.Should().BeGreaterThan(0);
        ((int)Enum.Parse<SharedLibrary.Intelligence.VideoLab.JobLifecycleStage>(resp.FinalStage))
            .Should().BeLessThan((int)SharedLibrary.Intelligence.VideoLab.JobLifecycleStage.AssetsReady);
    }

    // ─── Premium3D intent → all Blender → all async worker ───────────────

    [Fact]
    public void Plan_Premium3D_RoutesAllScenesToBlenderAsyncWorker()
    {
        var req = BasicRequest("Premium3D", PerfectScores());
        var resp = ((OkObjectResult)NewController().Plan(req).GetAwaiter().GetResult().Result!).Value
            .Should().BeOfType<CognitivePlanResponse>().Subject;

        resp.Routing.AsyncWorkerSceneCount.Should().Be(3);
        resp.Routing.SyncSceneCount.Should().Be(0);
        resp.AssetPlan.Model3DCount.Should().BeGreaterThan(0);
        resp.AssetPlan.Image2DCount.Should().Be(0);
        resp.SceneAssignments.Should().OnlyContain(s => s.EngineId == "blender-worker");
    }

    // ─── Mythological → battle scenes → BlenderParametric ────────────────

    [Fact]
    public void Plan_MythologicalEpic_BattleScenes_RouteToBlender()
    {
        var req = new CognitivePlanRequest(
            ScriptHash: "h",
            UserIntent: "MythologicalEpic",
            SceneHints: new[]
            {
                new SceneHintDto(1, IsDialogue: true),
                new SceneHintDto(2, IsBattle: true),
                new SceneHintDto(3, IsBattle: true),
            },
            SceneAssetIntents: new[]
            {
                new SceneAssetIntentDto(1, CharacterIds: new[] { "rama" }, NeedsVoice: true),
                new SceneAssetIntentDto(2, CharacterIds: new[] { "rama", "ravana" }),
                new SceneAssetIntentDto(3, CharacterIds: new[] { "rama", "ravana" }),
            },
            CandidateScores: PerfectScores());

        var resp = ((OkObjectResult)NewController().Plan(req).GetAwaiter().GetResult().Result!).Value
            .Should().BeOfType<CognitivePlanResponse>().Subject;

        resp.SceneAssignments.Single(s => s.SceneNumber == 1).EngineId.Should().Be("ffmpeg-cinematic");
        resp.SceneAssignments.Single(s => s.SceneNumber == 2).EngineId.Should().Be("blender-worker");
        resp.SceneAssignments.Single(s => s.SceneNumber == 3).EngineId.Should().Be("blender-worker");
        resp.Routing.AsyncWorkerSceneCount.Should().Be(2);
    }

    // ─── Validation: bad input → 400 ─────────────────────────────────────

    [Fact]
    public void Plan_NullBody_ReturnsBadRequest() =>
        NewController().Plan(null!).GetAwaiter().GetResult().Result.Should().BeOfType<BadRequestObjectResult>();

    [Fact]
    public void Plan_BlankScriptHash_ReturnsBadRequest()
    {
        var req = BasicRequest() with { ScriptHash = "" };
        NewController().Plan(req).GetAwaiter().GetResult().Result.Should().BeOfType<BadRequestObjectResult>();
    }

    [Fact]
    public void Plan_AutoIntent_ReturnsBadRequest_WithGuidance()
    {
        var req = BasicRequest("Auto");
        var bad = (BadRequestObjectResult)NewController().Plan(req).GetAwaiter().GetResult().Result!;
        bad.Value!.ToString()!.Should().Contain("ML.NET");
    }

    [Fact]
    public void Plan_UnknownIntent_ReturnsBadRequest()
    {
        var req = BasicRequest("CinematicWizardry");
        NewController().Plan(req).GetAwaiter().GetResult().Result.Should().BeOfType<BadRequestObjectResult>();
    }

    [Fact]
    public void Plan_EmptyHints_ReturnsBadRequest()
    {
        var req = BasicRequest() with { SceneHints = Array.Empty<SceneHintDto>() };
        NewController().Plan(req).GetAwaiter().GetResult().Result.Should().BeOfType<BadRequestObjectResult>();
    }

    // ─── Capability override is honored ──────────────────────────────────

    [Fact]
    public void Plan_CallerSuppliedCapabilities_AreHonored()
    {
        // Caller passes ONLY shotstack — Parallax2_5D scenes must fall back
        // through the default policy down to Slideshow, and route there.
        var req = BasicRequest("Parallax2_5D", PerfectScores()) with
        {
            Capabilities = new[]
            {
                new EngineCapabilityDto(
                    EngineId: "shotstack",
                    SupportedModes: new[] { "Slideshow" },
                    IsAsyncWorker: false,
                    MaxConcurrentJobs: 32,
                    RunningJobCount: 0,
                    IsHealthy: true,
                    Preference: 5),
            },
        };

        var resp = ((OkObjectResult)NewController().Plan(req).GetAwaiter().GetResult().Result!).Value
            .Should().BeOfType<CognitivePlanResponse>().Subject;

        resp.Routing.IsFullyRoutable.Should().BeTrue();
        resp.SceneAssignments.Should().OnlyContain(s => s.EngineId == "shotstack");
        resp.Routing.FallbackSceneCount.Should().BeGreaterThan(0,
            because: "Parallax2_5D fell back to Slideshow through the default policy.");
    }
}
