using Microsoft.Extensions.Configuration;
using SharedLibrary.Enums;
using SharedLibrary.Events;
using SharedLibrary.Models.World;
using TimelineService.Services;
using SharedLibrary.RenderIR;

namespace IntegrationTests;

public class TimelineServiceTests
{
    // ─── helpers ─────────────────────────────────────────────────────────────

    private static IConfiguration BuildConfig() => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Render:WidthPx"]               = "1920",
            ["Render:HeightPx"]              = "1080",
            ["Render:Fps"]                   = "30",
            ["Render:Codec"]                 = "h264",
            ["Render:Container"]             = "mp4",
            ["Timeline:IRSchemaVersion"]     = "1.0",
            ["Timeline:DefaultParallaxFactor"]= "1.0",
        })
        .Build();

    private static ITimelineService BuildService()
    {
        var lanes  = new DefaultLaneAssigner();
        var beats  = new DefaultBeatSync();
        var camera = new EmotionDrivenCameraPolicy();
        var tracks = new DefaultTrackCompiler(lanes, beats, new DefaultVisemeMapper());
        var ir     = new DefaultRenderIRCompiler(BuildConfig());
        return new DefaultTimelineService(tracks, camera, ir);
    }

    private static WorldState MakeWorld(
        EmotionTag sceneEmotion = EmotionTag.Joy,
        WeatherState weather = WeatherState.Clear,
        double emotionalDelta = 0.2,
        TransitionHint transition = TransitionHint.Cut,
        bool addWetEdge = false)
    {
        var s1 = new Scene("s1", 0, "Farmer walks", 0,  5);
        var s2 = new Scene("s2", 1, "Rain falls",   5,  4);
        var scenes = new[] { s1, s2 };

        var beats = new[]
        {
            new Beat("s1", 1.0, "b1"),
            new Beat("s1", 3.5, "b2"),
            new Beat("s2", 6.0, "b3"),
        };
        var arc = new[] { new EmotionArcPoint(0, sceneEmotion, 0.8) };

        var reasoning = new ReasoningLayer(new Dictionary<string, SceneReasoning>
        {
            ["s1"] = new(
                Entities:  new[] { new Entity("farmer-01", "character", "farmer", "indian_rural") },
                Verbs:     new[] { new VerbEvent("farmer-01", "walk", 0.5, 3.0, "easeInOut") },
                Environment: "village", Terrain: "soil",
                Weather: WeatherState.Clear, TimeOfDay: TimeOfDay.Morning,
                DominantEmotion: sceneEmotion, Movement: MovementIntensity.Moderate,
                RequiresInteraction: false, RequiresPhysics: false),
            ["s2"] = new(
                Entities:  new[] { new Entity("farmer-01", "character", "farmer") },
                Verbs:     new[] { new VerbEvent("farmer-01", "run", 5.5, 2.0, "easeIn") },
                Environment: "village", Terrain: "soil",
                Weather: weather, TimeOfDay: TimeOfDay.Morning,
                DominantEmotion: EmotionTag.Grief, Movement: MovementIntensity.Vigorous,
                RequiresInteraction: false, RequiresPhysics: false),
        });

        var carried = addWetEdge
            ? new Dictionary<string, string> { ["ground"] = "wet" }
            : new Dictionary<string, string>();
        var continuity = new ContinuityLayer(new[]
        {
            new SceneContinuityEdge("s1", "s2", carried,
                new Dictionary<string, string>(), emotionalDelta, transition),
        });

        var plan = new PlanLayer(new[]
        {
            new AssetPlanItem("farmer-01", "character", "farmer", "walk", "indian_rural",
                new[] { "village" }, PlanItemState.Reuse, Guid.NewGuid(), 0.9),
            new AssetPlanItem("sky-bg",    "environment", "sky",   null,  null,
                new[] { "sky", "bg" }, PlanItemState.Reuse, Guid.NewGuid(), 0.9),
            new AssetPlanItem("rain-fx",   "sprite", "rain", null, null,
                new[] { "weather", "LightRain" }, PlanItemState.Reuse, Guid.NewGuid(), 0.9),
            new AssetPlanItem("voice-hi",  "voice", "narration-hi", null, null,
                Array.Empty<string>(), PlanItemState.Reuse, Guid.NewGuid(), 1.0),
        }, Array.Empty<DependencyEdge>(),
           new Dictionary<string, double>(), 0m, PlanStatus.Locked, DateTime.UtcNow);

        var assets = new AssetsLayer(new[]
        {
            new AssetResolution("farmer-01", Guid.NewGuid(), "/media/farmer.png", "hash-farmer", 0.95, 0.95),
            new AssetResolution("sky-bg",    Guid.NewGuid(), "/media/sky.png",    "hash-sky",    0.90, 1.00),
            new AssetResolution("rain-fx",   Guid.NewGuid(), "/media/rain.png",   "hash-rain",   0.85, 1.00),
            new AssetResolution("voice-hi",  Guid.NewGuid(), "/media/voice.mp3",  "hash-voice",  1.00, 1.00),
        });

        return new WorldState(
            JobId: Guid.NewGuid(), Version: 1, ParentVersion: null,
            ContentHash: "w-hash", CreatedAt: DateTime.UtcNow,
            RenderModes: RenderMode.Slideshow,
            Script: new ScriptLayer(scenes, beats, arc),
            Reasoning: reasoning,
            Continuity: continuity,
            Plan: plan,
            Assets: assets);
    }

    // ─── LaneAssigner ────────────────────────────────────────────────────────

    [Fact]
    public void LaneAssigner_MapsCategoriesToSpecLanes()
    {
        var la = new DefaultLaneAssigner();
        la.Assign("environment", new[] { "sky", "bg" }).Should().Be(Lanes.SkyBg);
        la.Assign("environment", new[] { "village" }).Should().Be(Lanes.Midground);
        la.Assign("character",  null).Should().Be(Lanes.Characters);
        la.Assign("prop",       null).Should().Be(Lanes.Props);
        la.Assign("fx",         null).Should().Be(Lanes.Fx);
        la.Assign("caption",    null).Should().Be(Lanes.Captions);
        la.Assign("sfx",        null).Should().Be(Lanes.Sfx);
        la.Assign("music",      null).Should().Be(Lanes.Music);
        la.Assign("voice",      null).Should().Be(Lanes.Voice);
        la.Assign("sprite",     new[] { "weather" }).Should().Be(Lanes.WeatherResidue);
    }

    // ─── CameraPolicy ────────────────────────────────────────────────────────

    [Fact]
    public void CameraPolicy_JoyWidensAndMovesFasterThanGrief()
    {
        var cam = new EmotionDrivenCameraPolicy();
        var joy   = cam.KeyframesFor(EmotionTag.Joy,   MovementIntensity.Moderate, 0, 4000);
        var grief = cam.KeyframesFor(EmotionTag.Grief, MovementIntensity.Moderate, 0, 4000);

        joy.Should().HaveCount(3);
        grief.Should().HaveCount(3);
        // Joy ends more zoomed than it starts (opens up) and faster than grief's slow push.
        var joyDelta   = joy[^1].Zoom   - joy[0].Zoom;
        var griefDelta = grief[^1].Zoom - grief[0].Zoom;
        joyDelta.Should().BeGreaterThan(griefDelta);
    }

    [Fact]
    public void CameraPolicy_FearShakesMoreThanCalm()
    {
        var cam = new EmotionDrivenCameraPolicy();
        var fear = cam.KeyframesFor(EmotionTag.Fear, MovementIntensity.Vigorous, 0, 3000);
        var calm = cam.KeyframesFor(EmotionTag.Calm, MovementIntensity.Still,    0, 3000);
        fear.Max(k => k.Shake).Should().BeGreaterThan(calm.Max(k => k.Shake));
    }

    // ─── BeatSync ────────────────────────────────────────────────────────────

    [Fact]
    public void BeatSync_SnapsCandidateKeyframeToNearestBeatInWindow()
    {
        var sync = new DefaultBeatSync();
        var beats = new[] { new Beat("s1", 1.0, "b1"), new Beat("s1", 3.5, "b2") };
        var props = new Dictionary<string, double> { ["opacity"] = 1 };
        var cands = new[] { new Keyframe(1050, props), new Keyframe(2000, props) };

        var result = sync.Snap(cands, beats, "s1", snapWindowMs: 120);

        result[0].AtMs.Should().Be(1000, "1050ms is within 120ms of beat@1000ms");
        result[1].AtMs.Should().Be(2000, "2000ms has no beat within 120ms window");
    }

    [Fact]
    public void BeatSync_IsDeterministic()
    {
        var sync = new DefaultBeatSync();
        var beats = new[] { new Beat("s1", 1.0, "b1"), new Beat("s1", 2.0, "b2") };
        var props = new Dictionary<string, double> { ["o"] = 1 };
        var cands = new[] { new Keyframe(950, props), new Keyframe(1950, props) };
        var a = sync.Snap(cands, beats, "s1");
        var b = sync.Snap(cands, beats, "s1");
        a.Select(k => k.AtMs).Should().Equal(b.Select(k => k.AtMs));
    }

    // ─── TrackCompiler ───────────────────────────────────────────────────────

    [Fact]
    public void TrackCompiler_PlacesAssetsOnCorrectLanes()
    {
        var svc = BuildService();
        var world = MakeWorld();

        var result = svc.Compile(world);

        // Each scene × 4 assets = 8 tracks.
        result.Timeline.Tracks.Should().HaveCount(8);
        result.Timeline.Tracks.Select(t => t.Lane).Should()
            .Contain(new[] { Lanes.SkyBg, Lanes.WeatherResidue, Lanes.Characters, Lanes.Voice });
    }

    [Fact]
    public void TrackCompiler_EmitsWeatherResidueFxWhenContinuityCarriesWet()
    {
        var svc = BuildService();
        var world = MakeWorld(weather: WeatherState.Clear, addWetEdge: true);

        var result = svc.Compile(world);

        result.Timeline.FxLanes.Should().Contain(fx =>
            fx.Lane == Lanes.WeatherResidue && fx.Kind == "wet-ground");
    }

    [Fact]
    public void TrackCompiler_EmitsRainFxWhenWeatherIsHeavyRain()
    {
        var svc = BuildService();
        var world = MakeWorld(weather: WeatherState.HeavyRain);

        var result = svc.Compile(world);

        result.Timeline.FxLanes.Should().Contain(fx =>
            fx.Lane == Lanes.WeatherResidue && fx.Kind == "rain-heavy" && fx.Intensity >= 0.99);
    }

    // ─── RenderIRCompiler ────────────────────────────────────────────────────

    [Fact]
    public void RenderIR_DedupsInputsByContentHash_AndPreservesLaneOrder()
    {
        var svc = BuildService();
        var world = MakeWorld();

        var result = svc.Compile(world);

        // 4 distinct assets → 4 inputs (no dupes in our sample); input IDs are unique.
        result.Render.Inputs.Select(i => i.ContentHash).Distinct().Count()
            .Should().Be(result.Render.Inputs.Count);

        // Layer order is monotonically increasing by (lane asc, startMs asc).
        var layers = result.Render.Layers;
        for (int i = 1; i < layers.Count; i++)
        {
            var prevLane = int.Parse(layers[i - 1].Params["lane"]);
            var curLane  = int.Parse(layers[i].Params["lane"]);
            curLane.Should().BeGreaterThanOrEqualTo(prevLane);
        }

        result.Render.Version.Should().Be("1.0");
        result.Render.Output.WidthPx.Should().Be(1920);
        result.Render.Output.Fps.Should().Be(30);
    }

    [Fact]
    public void RenderIR_EmitsCameraFilterWithKeyframes()
    {
        var svc = BuildService();
        var world = MakeWorld();
        var result = svc.Compile(world);

        var cam = result.Render.Filters.SingleOrDefault(f => f.Name == "camera");
        cam.Should().NotBeNull();
        cam!.Params["keyframes"].Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public void RenderIR_AudioGraphClassifiesVoiceInput()
    {
        var svc = BuildService();
        var world = MakeWorld();
        var result = svc.Compile(world);

        result.Render.Audio.VoiceInputIds.Should().NotBeEmpty();
    }

    [Fact]
    public void Compile_IsDeterministic_ForSameWorldState()
    {
        var svc = BuildService();
        var world = MakeWorld();

        var a = svc.Compile(world);
        var b = svc.Compile(world);

        System.Text.Json.JsonSerializer.Serialize(a.Render)
            .Should().Be(System.Text.Json.JsonSerializer.Serialize(b.Render));
    }

    // ─── DirectorAgent ───────────────────────────────────────────────────────

    [Fact]
    public void DirectorAgent_SuggestsCutInOnHighEmotionalDelta()
    {
        var agent = new RuleBasedDirectorAgent();
        var world = MakeWorld(emotionalDelta: 0.8);
        var svc = BuildService();
        var compiled = svc.Compile(world);

        var suggestions = agent.Suggest(world, compiled.Timeline);

        suggestions.Should().Contain(s => s.Kind == "cut-in" && s.SceneId == "s2");
    }

    [Fact]
    public void DirectorAgent_SuggestsSlowPushInOnGriefScene()
    {
        var agent = new RuleBasedDirectorAgent();
        var world = MakeWorld();                 // s2 DominantEmotion = Grief
        var svc = BuildService();
        var compiled = svc.Compile(world);

        var suggestions = agent.Suggest(world, compiled.Timeline);

        suggestions.Should().Contain(s => s.Kind == "slow-push-in" && s.SceneId == "s2");
    }

    [Fact]
    public void DirectorAgent_SuggestsWhipPanOnWeatherBridge()
    {
        var agent = new RuleBasedDirectorAgent();
        var world = MakeWorld(transition: TransitionHint.WeatherBridge);
        var svc = BuildService();
        var compiled = svc.Compile(world);

        var suggestions = agent.Suggest(world, compiled.Timeline);

        suggestions.Should().Contain(s => s.Kind == "whip-pan-bridge");
    }

    [Fact]
    public void DirectorAgent_Suggestions_AreDeterministic()
    {
        var agent = new RuleBasedDirectorAgent();
        var world = MakeWorld(emotionalDelta: 0.7, transition: TransitionHint.WeatherBridge);
        var svc = BuildService();
        var compiled = svc.Compile(world);

        var a = agent.Suggest(world, compiled.Timeline).Select(s => s.Id).ToArray();
        var b = agent.Suggest(world, compiled.Timeline).Select(s => s.Id).ToArray();
        a.Should().Equal(b);
    }

    // ─── End-to-end ──────────────────────────────────────────────────────────

    [Fact]
    public void EndToEnd_WorldStateToRenderIR_ProducesValidArtifacts()
    {
        var svc = BuildService();
        var world = MakeWorld(sceneEmotion: EmotionTag.Joy, weather: WeatherState.LightRain);

        var result = svc.Compile(world);

        result.Timeline.Tracks.Should().NotBeEmpty();
        result.Timeline.Cameras.Should().NotBeEmpty();
        result.Timeline.FxLanes.Should().NotBeEmpty();
        result.Timeline.TotalDurationMs.Should().Be(9000);

        result.Render.Version.Should().Be("1.0");
        result.Render.Inputs.Should().NotBeEmpty();
        result.Render.Layers.Should().NotBeEmpty();
        result.Render.Filters.Should().Contain(f => f.Name == "camera");
        result.Render.Output.Container.Should().Be("mp4");
    }

    [Fact]
    public void JobEventTypes_DirectorEditConstantExists()
    {
        JobEventTypes.DirectorEdit.Should().Be("DirectorEdit");
    }
}
