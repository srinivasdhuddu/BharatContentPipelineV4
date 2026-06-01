// Cinema OS Phase X · KAN-17 + KAN-26 (Story 1) — FirstMovieRenderer tests.
//
// Drives the renderer with a stubbed gateway HttpMessageHandler that fakes:
//   • POST /api/voice/synth        → ApiResponse envelope with WAV bytes
//   • POST /api/assetfactory/keyframe → ApiResponse envelope with PNG bytes
//   • POST /api/animator/animate   → writes a per-shot mp4 at outputPath
// The bulk /api/render/render submission is GONE in Story 1 — the final
// firstmovie.mp4 is now produced by FirstMovieShotConcat. We inject a stub
// IFirstMovieShotConcat that writes a placeholder final mp4 deterministically.
//
// Asserts:
//   • Manifest rewritten with VideoPath + VideoSha256 + ShotAssets[] and
//     each ShotAsset carries engine + shotMp4Sha256 + shotRenderElapsedSec.
//   • Per-shot mp4s land at shots/{beatId}.mp4 for every shot.
//   • Concat helper invoked once, with all shots in ShotIndex order.
//   • Failure stages preserved (load-manifest, voice-synth, keyframe,
//     animator, concat).
//   • Determinism: re-running on the same inputs produces the same final SHA.

using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using OrchestratorService.Services.FirstMovie;
using SharedLibrary.Director;
using SharedLibrary.FirstMovie;
using Xunit;

namespace IntegrationTests.FirstMovie;

public sealed class FirstMovieRendererTests : IDisposable
{
    private readonly string _outRoot;

    public FirstMovieRendererTests()
    {
        _outRoot = Path.Combine(Path.GetTempPath(), "kan17_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_outRoot);
    }

    public void Dispose()
    {
        try { if (Directory.Exists(_outRoot)) Directory.Delete(_outRoot, recursive: true); }
        catch { /* best effort */ }
    }

    [Fact]
    public async Task Render_FailsCleanly_WhenManifestMissing()
    {
        var sut = NewRenderer(new GatewayStub(_outRoot), new FakeConcat(_outRoot));
        var r = await sut.RenderAsync(new FirstMovieRenderRequest(), CancellationToken.None);
        r.Success.Should().BeFalse();
        r.FailureStage.Should().Be("load-manifest");
    }

    [Fact]
    public async Task Render_FailsCleanly_WhenVoiceServiceReturns503()
    {
        await WriteManifestAsync();
        var stub = new GatewayStub(_outRoot) { VoiceStatus = HttpStatusCode.ServiceUnavailable };
        var sut = NewRenderer(stub, new FakeConcat(_outRoot));

        var r = await sut.RenderAsync(new FirstMovieRenderRequest(), CancellationToken.None);

        r.Success.Should().BeFalse();
        r.FailureStage.Should().Be("voice-synth");
        r.VideoPath.Should().BeNull();
        var json = await File.ReadAllTextAsync(Path.Combine(_outRoot, "manifest.json"));
        json.Should().NotContain("\"videoPath\"");
    }

    [Fact]
    public async Task Render_FailsCleanly_WhenAssetFactoryReturns500()
    {
        await WriteManifestAsync();
        var stub = new GatewayStub(_outRoot) { KeyframeStatus = HttpStatusCode.InternalServerError };
        var sut = NewRenderer(stub, new FakeConcat(_outRoot));

        var r = await sut.RenderAsync(new FirstMovieRenderRequest(), CancellationToken.None);

        r.Success.Should().BeFalse();
        r.FailureStage.Should().Be("keyframe");
    }

    [Fact]
    public async Task Render_FailsCleanly_WhenAnimatorReturns500()
    {
        await WriteManifestAsync();
        var stub = new GatewayStub(_outRoot) { AnimatorStatus = HttpStatusCode.InternalServerError };
        var sut = NewRenderer(stub, new FakeConcat(_outRoot));

        var r = await sut.RenderAsync(new FirstMovieRenderRequest(), CancellationToken.None);

        r.Success.Should().BeFalse();
        r.FailureStage.Should().Be("animator");
    }

    [Fact]
    public async Task Render_FailsCleanly_WhenConcatThrows()
    {
        await WriteManifestAsync();
        var stub = new GatewayStub(_outRoot);
        var concat = new FakeConcat(_outRoot) { ThrowOnConcat = "ffmpeg crashed in xfade" };
        var sut = NewRenderer(stub, concat);

        var r = await sut.RenderAsync(new FirstMovieRenderRequest(), CancellationToken.None);

        r.Success.Should().BeFalse();
        r.FailureStage.Should().Be("concat");
        r.FailureDetail.Should().Contain("ffmpeg crashed in xfade");
    }

    [Fact]
    public async Task Render_HappyPath_EmitsPerShotMp4s_ConcatsFinal_AndUpdatesManifest()
    {
        await WriteManifestAsync();
        var stub = new GatewayStub(_outRoot);
        var concat = new FakeConcat(_outRoot);
        var sut = NewRenderer(stub, concat);

        var r = await sut.RenderAsync(new FirstMovieRenderRequest(), CancellationToken.None);

        r.Success.Should().BeTrue();
        r.VideoPath.Should().NotBeNull().And.Subject.As<string>().Should().EndWith("firstmovie.mp4");
        r.VideoSha256.Should().NotBeNullOrEmpty().And.HaveLength(64);
        File.Exists(r.VideoPath!).Should().BeTrue();

        // Voice WAVs persisted for every dialogue beat.
        Directory.GetFiles(Path.Combine(_outRoot, "voice"), "*.wav").Should().NotBeEmpty();
        // Keyframes persisted for every voice beat.
        Directory.GetFiles(Path.Combine(_outRoot, "keyframes"), "*.png").Should()
            .HaveCount(VoiceBeats.Count);
        // Per-shot mp4s persisted for every voice beat.
        Directory.GetFiles(Path.Combine(_outRoot, "shots"), "*.mp4").Should()
            .HaveCount(VoiceBeats.Count);

        // Manifest carries videoPath + videoSha256 + shotAssets[] + per-shot engine/sha/elapsed.
        var manifestJson = await File.ReadAllTextAsync(Path.Combine(_outRoot, "manifest.json"));
        manifestJson.Should().Contain("\"videoPath\"")
                    .And.Contain("\"videoSha256\"")
                    .And.Contain("\"shotAssets\"")
                    .And.Contain("\"engine\"")
                    .And.Contain("\"shotMp4Sha256\"");

        // Concat invoked exactly once with all shots in ShotIndex order.
        concat.Invocations.Should().Be(1);
        concat.LastRequest.Should().NotBeNull();
        concat.LastRequest!.Shots.Should().HaveCount(VoiceBeats.Count);
        concat.LastRequest!.Shots.Select(s => s.ShotIndex).Should().BeInAscendingOrder();
    }

    [Fact]
    public async Task Render_Reuses_PreExistingAssets_Without_ForceRebuild()
    {
        await WriteManifestAsync();
        var voiceDir = Path.Combine(_outRoot, "voice");
        var kfDir    = Path.Combine(_outRoot, "keyframes");
        var shotsDir = Path.Combine(_outRoot, "shots");
        Directory.CreateDirectory(voiceDir);
        Directory.CreateDirectory(kfDir);
        Directory.CreateDirectory(shotsDir);
        foreach (var b in VoiceBeats)
        {
            await File.WriteAllBytesAsync(Path.Combine(kfDir,    $"{b.Id}.png"), new byte[] { 0x89, 0x50, 0x4E, 0x47 });
            await File.WriteAllBytesAsync(Path.Combine(shotsDir, $"{b.Id}.mp4"), Encoding.ASCII.GetBytes("MP4-cached"));
            await File.WriteAllBytesAsync(Path.Combine(voiceDir, $"{b.Id}.wav"), Encoding.ASCII.GetBytes("RIFF"));
        }

        var stub = new GatewayStub(_outRoot);
        var concat = new FakeConcat(_outRoot);
        var sut = NewRenderer(stub, concat);

        var r = await sut.RenderAsync(new FirstMovieRenderRequest(ForceRebuild: false), CancellationToken.None);

        r.Success.Should().BeTrue();
        stub.VoiceRequests.Should().BeEmpty("voice clips already exist on disk");
        stub.KeyframeRequests.Should().BeEmpty("keyframes already exist on disk");
        stub.AnimatorRequests.Should().BeEmpty("per-shot mp4s already exist on disk");
    }

    [Fact]
    public async Task Render_IsDeterministic_ProducesSameSha_OnRerun()
    {
        await WriteManifestAsync();
        var stub1   = new GatewayStub(_outRoot);
        var concat1 = new FakeConcat(_outRoot);
        var sut1    = NewRenderer(stub1, concat1);
        var r1 = await sut1.RenderAsync(new FirstMovieRenderRequest(), CancellationToken.None);
        r1.Success.Should().BeTrue();
        var sha1 = r1.VideoSha256;

        // Second renderer instance, same inputs on disk, ForceRebuild = false.
        var stub2   = new GatewayStub(_outRoot);
        var concat2 = new FakeConcat(_outRoot);
        var sut2    = NewRenderer(stub2, concat2);
        var r2 = await sut2.RenderAsync(new FirstMovieRenderRequest(), CancellationToken.None);
        r2.Success.Should().BeTrue();
        r2.VideoSha256.Should().Be(sha1, "byte-identical re-render is the KAN-9 DoD #6 contract");
    }
    [Fact]

    public async Task Render_HappyPath_Cinematic3DShot_GoesThroughDispatcher()
    {
        // KAN-27: a non-voice Cinematic3D shot is rendered by the Cinematic3D
        // dispatcher (no Wav2Lip call, no Parallax call). The per-shot mp4
        // lands on disk and the manifest carries engine=Cinematic3D.
        await WriteManifestWithSingleNonVoiceShotAsync(ShotEngine.Cinematic3D);
        var stub        = new GatewayStub(_outRoot);
        var concat      = new FakeConcat(_outRoot);
        var parallax    = new FakeParallaxDispatcher(_outRoot);
        var cinematic3D = new FakeCinematic3DDispatcher(_outRoot);
        var sut = NewRenderer(stub, concat, parallax, cinematic3D);

        var r = await sut.RenderAsync(new FirstMovieRenderRequest(), CancellationToken.None);

        r.Success.Should().BeTrue();
        cinematic3D.Invocations.Should().Be(1, "Cinematic3D shots route through the cinematic3D dispatcher");
        cinematic3D.LastRequest!.Engine.Should().Be(ShotEngine.Cinematic3D);
        parallax.Invocations.Should().Be(0, "Cinematic3D shots must not hit the Parallax dispatcher");
        stub.AnimatorRequests.Should().BeEmpty("Cinematic3D shots must not hit the Wav2Lip animator");
        var manifestJson = await File.ReadAllTextAsync(Path.Combine(_outRoot, "manifest.json"));
        manifestJson.Should().Contain("\"engine\": \"Cinematic3D\"");
    }

    [Fact]
    public async Task Render_FailsHonestly_WhenCinematic3DDispatcherThrows()
    {
        // KAN-27: when the Cinematic3D dispatcher throws (env build down,
        // Blender queue down, missing rigged blend, etc.), the renderer must
        // surface the failure with stage="cinematic3d" — never silently fall
        // back to another engine.
        await WriteManifestWithSingleNonVoiceShotAsync(ShotEngine.Cinematic3D);
        var cinematic3D = new FakeCinematic3DDispatcher(_outRoot)
        {
            ThrowOnDispatch = "Blender queue unhealthy (queue depth 9999)"
        };
        var sut = NewRenderer(new GatewayStub(_outRoot), new FakeConcat(_outRoot),
                              new FakeParallaxDispatcher(_outRoot), cinematic3D);
        var r = await sut.RenderAsync(new FirstMovieRenderRequest(), CancellationToken.None);
        r.Success.Should().BeFalse();
        r.FailureStage.Should().Be("cinematic3d");
        r.FailureDetail.Should().Contain("Blender queue unhealthy");
    }

    [Fact]
    public async Task Render_HappyPath_TalkingCharacter3DShot_GoesThroughDispatcher()
    {
        // KAN-30 contract: a voice-bearing TalkingCharacter3D shot routes through
        // the new dispatcher (no Wav2Lip animator call), the per-shot mp4 lands
        // on disk, drift surfaces in the manifest, and parallax/cinematic3D are
        // not invoked.
        await WriteManifestWithSingleVoiceShotAsync(ShotEngine.TalkingCharacter3D);
        var stub      = new GatewayStub(_outRoot);
        var concat    = new FakeConcat(_outRoot);
        var parallax  = new FakeParallaxDispatcher(_outRoot);
        var cine      = new FakeCinematic3DDispatcher(_outRoot);
        var tc3d      = new FakeTalkingCharacter3DDispatcher(_outRoot) { ReportedDriftMs = 22.0 };
        var sut = NewRenderer(stub, concat, parallax, cine, tc3d);

        var r = await sut.RenderAsync(new FirstMovieRenderRequest(), CancellationToken.None);

        r.Success.Should().BeTrue();
        tc3d.Invocations.Should().Be(1);
        tc3d.LastRequest!.Engine.Should().Be(ShotEngine.TalkingCharacter3D);
        tc3d.LastRequest!.VoicePath.Should().NotBeNull("TalkingCharacter3D requires voice");
        parallax.Invocations.Should().Be(0);
        cine.Invocations.Should().Be(0);
        stub.AnimatorRequests.Should().BeEmpty("TC3D shots must not hit the Wav2Lip animator");
        var manifestJson = await File.ReadAllTextAsync(Path.Combine(_outRoot, "manifest.json"));
        manifestJson.Should().Contain("\"engine\": \"TalkingCharacter3D\"");
        manifestJson.Should().Contain("\"lipSyncDriftMs\": 22");
        manifestJson.Should().Contain("\"qc\": \"ok\"");
    }

    [Fact]
    public async Task Render_FailsHonestly_WhenTalkingCharacter3DDispatcherThrows()
    {
        await WriteManifestWithSingleVoiceShotAsync(ShotEngine.TalkingCharacter3D);
        var tc3d = new FakeTalkingCharacter3DDispatcher(_outRoot)
        {
            ThrowOnDispatch = "Rigging service down (jaw-bone driver unavailable)"
        };
        var sut = NewRenderer(new GatewayStub(_outRoot), new FakeConcat(_outRoot),
                              new FakeParallaxDispatcher(_outRoot), new FakeCinematic3DDispatcher(_outRoot), tc3d);
        var r = await sut.RenderAsync(new FirstMovieRenderRequest(), CancellationToken.None);
        r.Success.Should().BeFalse();
        r.FailureStage.Should().Be("talkingchar3d");
        r.FailureDetail.Should().Contain("Rigging service down");
    }

    [Fact]
    public async Task Render_HappyPath_Parallax2_5DShot_GoesThroughDispatcher()
    {
        // KAN-28 contract: a non-voice Parallax2_5D shot is rendered by the
        // dispatcher (no Wav2Lip call), the per-shot mp4 lands on disk, and
        // the manifest carries engine=Parallax2_5D + shotMp4Sha256 for that
        // shot.
        await WriteManifestWithSingleNonVoiceShotAsync(ShotEngine.Parallax2_5D);
        var stub     = new GatewayStub(_outRoot);
        var concat   = new FakeConcat(_outRoot);
        var parallax = new FakeParallaxDispatcher(_outRoot);
        var sut = NewRenderer(stub, concat, parallax);

        var r = await sut.RenderAsync(new FirstMovieRenderRequest(), CancellationToken.None);

        r.Success.Should().BeTrue();
        parallax.Invocations.Should().Be(1, "Parallax2_5D shots route through the dispatcher");
        parallax.LastRequest!.Engine.Should().Be(ShotEngine.Parallax2_5D);
        parallax.LastRequest!.VoicePath.Should().BeNull("non-voice shot has no audio to mux");
        stub.AnimatorRequests.Should().BeEmpty("non-voice Parallax shots must not hit the Wav2Lip animator");
        var manifestJson = await File.ReadAllTextAsync(Path.Combine(_outRoot, "manifest.json"));
        manifestJson.Should().Contain("\"engine\": \"Parallax2_5D\"");
    }

    [Fact]
    public async Task Render_HappyPath_SlideshowShot_RoutesToParallaxDispatcher()
    {
        // KAN-28: Slideshow piggybacks on the Parallax dispatcher with a
        // flat camera (amount=0). Validates the engine routes there too.
        await WriteManifestWithSingleNonVoiceShotAsync(ShotEngine.Slideshow);
        var parallax = new FakeParallaxDispatcher(_outRoot);
        var sut = NewRenderer(new GatewayStub(_outRoot), new FakeConcat(_outRoot), parallax);
        var r = await sut.RenderAsync(new FirstMovieRenderRequest(), CancellationToken.None);
        r.Success.Should().BeTrue();
        parallax.Invocations.Should().Be(1);
        parallax.LastRequest!.Engine.Should().Be(ShotEngine.Slideshow);
    }

    private async Task WriteManifestWithSingleNonVoiceShotAsync(ShotEngine engine = ShotEngine.Parallax2_5D)
    {
        var b = CanonicalScript.Beats.First(x => string.IsNullOrWhiteSpace(x.Speaker));
        var shot = new ShotEntry(
            Index: 0, BeatId: b.Id, SceneId: b.SceneId,
            Engine: engine,
            Shot: ShotType.Wide, Lens: Lens.Wide24mm, Camera: CameraMove.PushIn,
            Lighting: "natural", DurationSec: b.DurationSec,
            VoiceSpeaker: null, LipSync: false,
            Emotion: b.Emotion, BgmMood: BgmMood.Reflective, CutToNext: CutStyle.HardCut,
            EnvironmentId: b.EnvironmentId, Characters: b.Characters,
            Dialogue: null, Notes: null);
        var plan = new ShotPlan("plan_test_kan26_nonvoice", CanonicalScript.ScriptId,
            b.DurationSec, new[] { shot }, new string('a', 64));
        var manifest = new FirstMovieManifest(
            ScriptId: CanonicalScript.ScriptId,
            PlanId: "plan_test_kan26_nonvoice",
            CognitiveBundleHash: new string('a', 64),
            RenderTier: "CinemaX",
            TotalDurationSec: b.DurationSec,
            ShotCount: 1,
            Plan: plan,
            Analysis: BuildAnalysis(),
            CreatedAtUtc: "2026-01-01T00:00:00.0000000Z");
        var json = JsonSerializer.Serialize(manifest, new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() }
        });
        await File.WriteAllTextAsync(Path.Combine(_outRoot, "manifest.json"), json);
    }

    /// <summary>
    /// KAN-30 helper: write a manifest with one voice-bearing shot pinned to
    /// the requested engine. The voice synth path runs (GatewayStub answers
    /// /api/voice/synth) so the renderer feeds a real voicePath into the
    /// dispatcher under test.
    /// </summary>
    private async Task WriteManifestWithSingleVoiceShotAsync(ShotEngine engine = ShotEngine.TalkingCharacter3D)
    {
        var b = CanonicalScript.Beats.First(x => !string.IsNullOrWhiteSpace(x.Speaker));
        var characters = b.Characters is { Count: > 0 }
            ? b.Characters
            : new List<string> { b.Speaker! };
        var shot = new ShotEntry(
            Index: 0, BeatId: b.Id, SceneId: b.SceneId,
            Engine: engine,
            Shot: ShotType.Medium, Lens: Lens.Portrait50mm, Camera: CameraMove.Static,
            Lighting: "rim", DurationSec: b.DurationSec,
            VoiceSpeaker: b.Speaker,
            LipSync: true,
            Emotion: b.Emotion, BgmMood: BgmMood.Reflective, CutToNext: CutStyle.HardCut,
            EnvironmentId: b.EnvironmentId, Characters: characters,
            Dialogue: b.DialogueText, Notes: null);
        var plan = new ShotPlan("plan_test_kan30_voice", CanonicalScript.ScriptId,
            b.DurationSec, new[] { shot }, new string('a', 64));
        var manifest = new FirstMovieManifest(
            ScriptId: CanonicalScript.ScriptId,
            PlanId: "plan_test_kan30_voice",
            CognitiveBundleHash: new string('a', 64),
            RenderTier: "CinemaX",
            TotalDurationSec: b.DurationSec,
            ShotCount: 1,
            Plan: plan,
            Analysis: BuildAnalysis(),
            CreatedAtUtc: "2026-01-01T00:00:00.0000000Z");
        var json = JsonSerializer.Serialize(manifest, new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() }
        });
        await File.WriteAllTextAsync(Path.Combine(_outRoot, "manifest.json"), json);
    }
    // ── fixtures ─────────────────────────────────────────────────────────

    private FirstMovieRenderer NewRenderer(GatewayStub stub, FakeConcat concat)
        => NewRenderer(stub, concat, new FakeParallaxDispatcher(_outRoot), new FakeCinematic3DDispatcher(_outRoot), new FakeTalkingCharacter3DDispatcher(_outRoot));

    private FirstMovieRenderer NewRenderer(GatewayStub stub, FakeConcat concat, FakeParallaxDispatcher parallax)
        => NewRenderer(stub, concat, parallax, new FakeCinematic3DDispatcher(_outRoot), new FakeTalkingCharacter3DDispatcher(_outRoot));

    private FirstMovieRenderer NewRenderer(
        GatewayStub stub,
        FakeConcat concat,
        FakeParallaxDispatcher parallax,
        FakeCinematic3DDispatcher cinematic3D)
        => NewRenderer(stub, concat, parallax, cinematic3D, new FakeTalkingCharacter3DDispatcher(_outRoot));

    private FirstMovieRenderer NewRenderer(
        GatewayStub stub,
        FakeConcat concat,
        FakeParallaxDispatcher parallax,
        FakeCinematic3DDispatcher cinematic3D,
        FakeTalkingCharacter3DDispatcher talkingChar3D)
    {
        var http = new HttpClient(stub) { BaseAddress = new Uri("http://gateway.test/") };
        var opts = Options.Create(new FirstMovieOptions
        {
            OutputRoot = _outRoot,
            GatewayBaseUrl = "http://gateway.test/"
        });
        return new FirstMovieRenderer(http, opts, concat, parallax, cinematic3D, talkingChar3D, NullLogger<FirstMovieRenderer>.Instance);
    }

    private async Task WriteManifestAsync()
    {
        var manifest = new FirstMovieManifest(
            ScriptId:            CanonicalScript.ScriptId,
            PlanId:              "plan_test_kan17",
            CognitiveBundleHash: new string('a', 64),
            RenderTier:          "CinemaX",
            TotalDurationSec:    VoiceBeats.Sum(b => b.DurationSec),
            ShotCount:           VoiceBeats.Count,
            Plan:                BuildPlan(),
            Analysis:            BuildAnalysis(),
            CreatedAtUtc:        "2026-01-01T00:00:00.0000000Z");
        var json = JsonSerializer.Serialize(manifest, new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() }
        });
        await File.WriteAllTextAsync(Path.Combine(_outRoot, "manifest.json"), json);
    }

    /// <summary>
    /// Story 1 (KAN-26) scope is the Wav2Lip talking-head path only. Non-voice
    /// beats (action / establishing / revelation) need the Parallax/Slideshow
    /// dispatcher landing in story 2 — they are filtered out of the test plan
    /// here so the renderer's honest-fail message stays a separate test.
    /// </summary>
    private static IReadOnlyList<DirectorBeat> VoiceBeats =>
        CanonicalScript.Beats.Where(b => !string.IsNullOrWhiteSpace(b.Speaker)).ToList();

    private static ShotPlan BuildPlan()
    {
        var voiceBeats = VoiceBeats;
        var shots = new List<ShotEntry>();
        for (int i = 0; i < voiceBeats.Count; i++)
        {
            var b = voiceBeats[i];
            shots.Add(new ShotEntry(
                Index: i, BeatId: b.Id, SceneId: b.SceneId,
                Engine: ShotEngine.TalkingCharacter2D,
                Shot: ShotType.Medium, Lens: Lens.Portrait50mm, Camera: CameraMove.Static,
                Lighting: "rim", DurationSec: b.DurationSec,
                VoiceSpeaker: b.Speaker,
                LipSync: !string.IsNullOrWhiteSpace(b.Speaker),
                Emotion: b.Emotion, BgmMood: BgmMood.Reflective, CutToNext: CutStyle.HardCut,
                EnvironmentId: b.EnvironmentId, Characters: b.Characters,
                Dialogue: b.DialogueText, Notes: null));
        }
        return new ShotPlan(
            PlanId: "plan_test_kan17", ScriptId: CanonicalScript.ScriptId,
            TotalDurationSec: voiceBeats.Sum(b => b.DurationSec), Shots: shots,
            CognitiveBundleHash: new string('a', 64));
    }

    private static ScriptAnalysis BuildAnalysis() => new(
        ScriptId: CanonicalScript.ScriptId,
        TotalBeats: VoiceBeats.Count, TotalScenes: 1,
        TotalDurationSec: VoiceBeats.Sum(b => b.DurationSec), DialogueRatio: 1.0,
        Density: Array.Empty<BeatDensityPoint>(),
        EmotionArc: Array.Empty<EmotionArcPoint>(),
        SpeakerBalance: Array.Empty<SpeakerShare>(),
        Pacing: Array.Empty<ScenePacing>());

    private sealed class FakeConcat : IFirstMovieShotConcat
    {
        private readonly string _root;
        public int Invocations { get; private set; }
        public ShotConcatRequest? LastRequest { get; private set; }
        public string? ThrowOnConcat { get; set; }

        public FakeConcat(string root) { _root = root; }

        public Task ConcatAsync(ShotConcatRequest request, CancellationToken ct)
        {
            Invocations++;
            LastRequest = request;
            if (ThrowOnConcat is not null) throw new InvalidOperationException(ThrowOnConcat);

            // Deterministic synthetic final mp4: concat the ordered per-shot bytes.
            using var fs = File.Create(request.OutputPath);
            foreach (var s in request.Shots.OrderBy(x => x.ShotIndex))
            {
                var bytes = File.ReadAllBytes(s.Mp4Path);
                fs.Write(bytes, 0, bytes.Length);
            }
            return Task.CompletedTask;
        }
    }

    private sealed class FakeParallaxDispatcher : IFirstMovieParallaxDispatcher
    {
        private readonly string _root;
        public int Invocations { get; private set; }
        public ParallaxShotRequest? LastRequest { get; private set; }
        public string? ThrowOnDispatch { get; set; }

        public FakeParallaxDispatcher(string root) { _root = root; }

        public Task DispatchAsync(ParallaxShotRequest request, CancellationToken ct)
        {
            Invocations++;
            LastRequest = request;
            if (ThrowOnDispatch is not null) throw new InvalidOperationException(ThrowOnDispatch);
            // Deterministic per-beat bytes (keyed on BeatId so re-render produces the same SHA).
            Directory.CreateDirectory(Path.GetDirectoryName(request.OutputPath)!);
            var seed = Encoding.UTF8.GetBytes($"{request.BeatId}-{request.Engine}-MP4");
            File.WriteAllBytes(request.OutputPath, seed);
            return Task.CompletedTask;
        }
    }

    private sealed class FakeCinematic3DDispatcher : IFirstMovieCinematic3DDispatcher
    {
        private readonly string _root;
        public int Invocations { get; private set; }
        public Cinematic3DShotRequest? LastRequest { get; private set; }
        public string? ThrowOnDispatch { get; set; }

        public FakeCinematic3DDispatcher(string root) { _root = root; }

        public Task DispatchAsync(Cinematic3DShotRequest request, CancellationToken ct)
        {
            Invocations++;
            LastRequest = request;
            if (ThrowOnDispatch is not null) throw new InvalidOperationException(ThrowOnDispatch);
            Directory.CreateDirectory(Path.GetDirectoryName(request.OutputPath)!);
            var seed = Encoding.UTF8.GetBytes($"{request.BeatId}-{request.Engine}-MP4");
            File.WriteAllBytes(request.OutputPath, seed);
            return Task.CompletedTask;
        }
    }

    private sealed class FakeTalkingCharacter3DDispatcher : IFirstMovieTalkingCharacter3DDispatcher
    {
        private readonly string _root;
        public int Invocations { get; private set; }
        public TalkingCharacter3DShotRequest? LastRequest { get; private set; }
        public string? ThrowOnDispatch { get; set; }
        public double? ReportedDriftMs { get; set; } = 18.0;
        public string ReportedQc { get; set; } = "ok";

        public FakeTalkingCharacter3DDispatcher(string root) { _root = root; }

        public Task<TalkingCharacter3DShotResult> DispatchAsync(TalkingCharacter3DShotRequest request, CancellationToken ct)
        {
            Invocations++;
            LastRequest = request;
            if (ThrowOnDispatch is not null) throw new InvalidOperationException(ThrowOnDispatch);
            Directory.CreateDirectory(Path.GetDirectoryName(request.OutputPath)!);
            var seed = Encoding.UTF8.GetBytes($"{request.BeatId}-{request.Engine}-MP4");
            File.WriteAllBytes(request.OutputPath, seed);
            return Task.FromResult(new TalkingCharacter3DShotResult(
                OutputPath: request.OutputPath,
                DriftMs:    ReportedDriftMs,
                Qc:         ReportedQc));
        }
    }

    private sealed class GatewayStub : HttpMessageHandler
    {
        private readonly string _outRoot;
        public HttpStatusCode VoiceStatus { get; set; } = HttpStatusCode.OK;
        public HttpStatusCode KeyframeStatus { get; set; } = HttpStatusCode.OK;
        public HttpStatusCode AnimatorStatus { get; set; } = HttpStatusCode.OK;

        public List<string> VoiceRequests { get; } = new();
        public List<string> KeyframeRequests { get; } = new();
        public List<string> AnimatorRequests { get; } = new();

        public GatewayStub(string outRoot)
        {
            _outRoot = outRoot;
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var path = request.RequestUri!.AbsolutePath;
            if (request.Method == HttpMethod.Post && path == "/api/voice/synth")
            {
                var body = request.Content is null ? "" : await request.Content.ReadAsStringAsync(ct);
                VoiceRequests.Add(body);
                if (VoiceStatus != HttpStatusCode.OK)
                    return new HttpResponseMessage(VoiceStatus) { Content = new StringContent("{\"success\":false,\"error\":\"down\"}") };
                return JsonOk(new
                {
                    success = true,
                    data = new
                    {
                        voiceSpeaker    = "krishna",
                        providerId      = "indic-tts",
                        voiceId         = "krishna-male-warm",
                        language        = "en-IN",
                        durationSeconds = 1.0,
                        wavBase64       = Convert.ToBase64String(Encoding.ASCII.GetBytes("RIFFstub"))
                    }
                });
            }
            if (request.Method == HttpMethod.Post && path == "/api/assetfactory/keyframe")
            {
                var body = request.Content is null ? "" : await request.Content.ReadAsStringAsync(ct);
                KeyframeRequests.Add(body);
                if (KeyframeStatus != HttpStatusCode.OK)
                    return new HttpResponseMessage(KeyframeStatus) { Content = new StringContent("{\"success\":false,\"error\":\"down\"}") };
                return JsonOk(new
                {
                    success = true,
                    data = new
                    {
                        pngBase64 = Convert.ToBase64String(new byte[] { 0x89, 0x50, 0x4E, 0x47 }),
                        sha256 = "deadbeef"
                    }
                });
            }
            if (request.Method == HttpMethod.Post && path == "/api/animator/animate")
            {
                var body = request.Content is null ? "" : await request.Content.ReadAsStringAsync(ct);
                AnimatorRequests.Add(body);
                if (AnimatorStatus != HttpStatusCode.OK)
                    return new HttpResponseMessage(AnimatorStatus) { Content = new StringContent("{\"success\":false,\"error\":\"down\"}") };

                // Real animator writes mp4 at outputPath. Emulate that here so
                // the renderer's File.Exists check after the animator call passes.
                string? outputPath = null;
                if (!string.IsNullOrEmpty(body))
                {
                    using var doc = JsonDocument.Parse(body);
                    if (doc.RootElement.TryGetProperty("outputPath", out var op))
                        outputPath = op.GetString();
                }
                if (!string.IsNullOrEmpty(outputPath))
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);
                    // Deterministic per-beat bytes (file name == beat id).
                    var seed = Encoding.UTF8.GetBytes(Path.GetFileNameWithoutExtension(outputPath));
                    await File.WriteAllBytesAsync(outputPath, seed.Concat(Encoding.ASCII.GetBytes("-MP4")).ToArray(), ct);
                }
                return JsonOk(new
                {
                    success = true,
                    data = new
                    {
                        videoPath = outputPath ?? "(animator-managed)",
                        mp4Base64 = (string?)null,
                        sha256 = "ab",
                        durationSec = 1.0
                    }
                });
            }
            return new HttpResponseMessage(HttpStatusCode.NotFound) { Content = new StringContent($"unmapped: {request.Method} {path}") };
        }

        private static HttpResponseMessage JsonOk(object body) =>
            new(HttpStatusCode.OK) { Content = JsonContent.Create(body) };
    }
}
