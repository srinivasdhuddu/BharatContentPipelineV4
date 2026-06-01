// Cinema OS Phase X · KAN-29 (Story 5) — engine-override end-to-end tests.
//
// Story 5 wires the Cinema OS UX render-mode dropdown into the orchestrator.
// The renderer accepts `EngineOverride` (job-wide pin) and `EngineOverrides`
// (per-beat pins, which win over the job-wide pin). Per-beat-not-present
// shots inherit either the job-wide pin or, in its absence, the director's
// per-beat choice from `manifest.plan`.
//
// Hard rule (preserved): a shot whose engine cannot be served fails honestly
// — never silently degraded. Reproducibility: the same script + same override
// must produce the same per-shot dispatch path on every run.

using System.Text.Json;
using FluentAssertions;
using OrchestratorService.Services.FirstMovie;
using SharedLibrary.Director;
using SharedLibrary.FirstMovie;
using Xunit;

namespace IntegrationTests.FirstMovie;

public sealed class FirstMovieEngineOverrideTests
{
    [Fact]
    public void ApplyEngineOverrides_NoOverride_ReturnsSameManifest()
    {
        var manifest = ManifestWith(
            (b: "b1", e: ShotEngine.Cinematic3D),
            (b: "b2", e: ShotEngine.Parallax2_5D));
        var req = new FirstMovieRenderRequest();

        var result = FirstMovieRenderer.ApplyEngineOverrides(manifest, req);

        result.Plan.Shots[0].Engine.Should().Be(ShotEngine.Cinematic3D);
        result.Plan.Shots[1].Engine.Should().Be(ShotEngine.Parallax2_5D);
    }

    [Fact]
    public void ApplyEngineOverrides_JobWidePin_RewritesEveryShot()
    {
        var manifest = ManifestWith(
            (b: "b1", e: ShotEngine.Cinematic3D),
            (b: "b2", e: ShotEngine.Parallax2_5D),
            (b: "b3", e: ShotEngine.TalkingCharacter2D));
        var req = new FirstMovieRenderRequest(EngineOverride: ShotEngine.Slideshow);

        var result = FirstMovieRenderer.ApplyEngineOverrides(manifest, req);

        result.Plan.Shots.Should().AllSatisfy(s => s.Engine.Should().Be(ShotEngine.Slideshow));
    }

    [Fact]
    public void ApplyEngineOverrides_PerBeatPin_BeatsJobWidePin()
    {
        var manifest = ManifestWith(
            (b: "b1", e: ShotEngine.Parallax2_5D),
            (b: "b2", e: ShotEngine.Parallax2_5D),
            (b: "b3", e: ShotEngine.Parallax2_5D));
        var req = new FirstMovieRenderRequest(
            EngineOverride: ShotEngine.Slideshow,
            EngineOverrides: new Dictionary<string, ShotEngine>
            {
                ["b2"] = ShotEngine.Cinematic3D
            });

        var result = FirstMovieRenderer.ApplyEngineOverrides(manifest, req);

        result.Plan.Shots[0].Engine.Should().Be(ShotEngine.Slideshow);
        result.Plan.Shots[1].Engine.Should().Be(ShotEngine.Cinematic3D);
        result.Plan.Shots[2].Engine.Should().Be(ShotEngine.Slideshow);
    }

    [Fact]
    public void ApplyEngineOverrides_PerBeatPin_NoJobWide_LeavesOtherShotsAlone()
    {
        var manifest = ManifestWith(
            (b: "b1", e: ShotEngine.Cinematic3D),
            (b: "b2", e: ShotEngine.Parallax2_5D));
        var req = new FirstMovieRenderRequest(
            EngineOverrides: new Dictionary<string, ShotEngine>
            {
                ["b1"] = ShotEngine.Slideshow
            });

        var result = FirstMovieRenderer.ApplyEngineOverrides(manifest, req);

        result.Plan.Shots[0].Engine.Should().Be(ShotEngine.Slideshow);
        result.Plan.Shots[1].Engine.Should().Be(ShotEngine.Parallax2_5D);
    }

    [Fact]
    public void ApplyEngineOverrides_EmptyDictionaryBehavesAsNull()
    {
        var manifest = ManifestWith((b: "b1", e: ShotEngine.Cinematic3D));
        var req = new FirstMovieRenderRequest(EngineOverrides: new Dictionary<string, ShotEngine>());

        var result = FirstMovieRenderer.ApplyEngineOverrides(manifest, req);

        result.Plan.Shots[0].Engine.Should().Be(ShotEngine.Cinematic3D);
    }

    [Fact]
    public void ApplyEngineOverrides_UnknownBeatIdInDictionary_IsIgnored()
    {
        var manifest = ManifestWith((b: "b1", e: ShotEngine.Parallax2_5D));
        var req = new FirstMovieRenderRequest(
            EngineOverrides: new Dictionary<string, ShotEngine>
            {
                ["does-not-exist"] = ShotEngine.Slideshow
            });

        var result = FirstMovieRenderer.ApplyEngineOverrides(manifest, req);

        result.Plan.Shots.Should().HaveCount(1);
        result.Plan.Shots[0].Engine.Should().Be(ShotEngine.Parallax2_5D);
    }

    [Fact]
    public void ApplyEngineOverrides_IsDeterministic_SameInputProducesSameOutputTwice()
    {
        var manifest = ManifestWith(
            (b: "b1", e: ShotEngine.Cinematic3D),
            (b: "b2", e: ShotEngine.TalkingCharacter2D),
            (b: "b3", e: ShotEngine.Parallax2_5D));
        var req = new FirstMovieRenderRequest(
            EngineOverride: ShotEngine.Slideshow,
            EngineOverrides: new Dictionary<string, ShotEngine>
            {
                ["b2"] = ShotEngine.Cinematic3D
            });

        var first  = FirstMovieRenderer.ApplyEngineOverrides(manifest, req);
        var second = FirstMovieRenderer.ApplyEngineOverrides(manifest, req);

        first.Plan.Shots.Select(s => s.Engine).Should()
            .Equal(second.Plan.Shots.Select(s => s.Engine));
    }

    [Fact]
    public void FirstMovieRenderRequest_JsonRoundTrip_PreservesOverrides()
    {
        var req = new FirstMovieRenderRequest(
            ManifestPath: null,
            OutputFileName: "out.mp4",
            ForceRebuild: true,
            EngineOverride: ShotEngine.Cinematic3D,
            EngineOverrides: new Dictionary<string, ShotEngine>
            {
                ["b_dialog"] = ShotEngine.TalkingCharacter3D,
                ["b_action"] = ShotEngine.Parallax2_5D
            });

        var opts = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() }
        };
        var json = JsonSerializer.Serialize(req, opts);
        json.Should().Contain("\"engineOverride\":\"Cinematic3D\"");
        json.Should().Contain("\"b_dialog\":\"TalkingCharacter3D\"");

        var roundTripped = JsonSerializer.Deserialize<FirstMovieRenderRequest>(json, opts);
        roundTripped.Should().NotBeNull();
        roundTripped!.EngineOverride.Should().Be(ShotEngine.Cinematic3D);
        roundTripped.EngineOverrides.Should().NotBeNull();
        roundTripped.EngineOverrides!["b_dialog"].Should().Be(ShotEngine.TalkingCharacter3D);
        roundTripped.EngineOverrides["b_action"].Should().Be(ShotEngine.Parallax2_5D);
        roundTripped.OutputFileName.Should().Be("out.mp4");
        roundTripped.ForceRebuild.Should().BeTrue();
    }

    [Fact]
    public void FirstMovieRenderRequest_JsonRoundTrip_NoOverrides_StaysBackwardCompatible()
    {
        // Existing KAN-26/27/28/30 callers send {} or only the legacy fields.
        // Deserialization must succeed without the new override fields and
        // ApplyEngineOverrides must short-circuit (no plan mutation).
        var json = "{\"forceRebuild\":false}";
        var opts = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
        var req = JsonSerializer.Deserialize<FirstMovieRenderRequest>(json, opts);
        req.Should().NotBeNull();
        req!.EngineOverride.Should().BeNull();
        req.EngineOverrides.Should().BeNull();

        var manifest = ManifestWith((b: "b1", e: ShotEngine.Cinematic3D));
        var result = FirstMovieRenderer.ApplyEngineOverrides(manifest, req);
        result.Plan.Shots[0].Engine.Should().Be(ShotEngine.Cinematic3D);
    }

    private static FirstMovieManifest ManifestWith(params (string b, ShotEngine e)[] beats)
    {
        var shots = new List<ShotEntry>();
        for (int i = 0; i < beats.Length; i++)
        {
            var (b, e) = beats[i];
            shots.Add(new ShotEntry(
                Index: i, BeatId: b, SceneId: "s1", Engine: e,
                Shot: ShotType.Medium, Lens: Lens.Portrait50mm, Camera: CameraMove.Static,
                Lighting: "rim", DurationSec: 4.0,
                VoiceSpeaker: null, LipSync: false,
                Emotion: "calm", BgmMood: BgmMood.Reflective, CutToNext: CutStyle.HardCut,
                EnvironmentId: "env-river", Characters: Array.Empty<string>(),
                Dialogue: null, Notes: null));
        }
        var plan = new ShotPlan(
            PlanId: "plan_kan29", ScriptId: "script_kan29",
            TotalDurationSec: shots.Sum(s => s.DurationSec), Shots: shots,
            CognitiveBundleHash: new string('a', 64));
        return new FirstMovieManifest(
            ScriptId:            "script_kan29",
            PlanId:              "plan_kan29",
            CognitiveBundleHash: new string('a', 64),
            RenderTier:          "CinemaX",
            TotalDurationSec:    plan.TotalDurationSec,
            ShotCount:           shots.Count,
            Plan:                plan,
            Analysis:            new ScriptAnalysis(
                                     ScriptId: "script_kan29",
                                     TotalBeats: shots.Count, TotalScenes: 1,
                                     TotalDurationSec: plan.TotalDurationSec, DialogueRatio: 0,
                                     Density: Array.Empty<BeatDensityPoint>(),
                                     EmotionArc: Array.Empty<EmotionArcPoint>(),
                                     SpeakerBalance: Array.Empty<SpeakerShare>(),
                                     Pacing: Array.Empty<ScenePacing>()),
            CreatedAtUtc:        "2026-05-06T00:00:00.0000000Z");
    }
}
