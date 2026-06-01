using CinematicRenderService.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using SharedLibrary.Enums;
using SharedLibrary.Models.World;
using TimelineService.Services;
using SharedLibrary.RenderIR;

namespace IntegrationTests;

public class CinematicRenderServiceTests
{
    // ─── helpers ─────────────────────────────────────────────────────────────

    private static IConfiguration Cfg(string outputRoot = "./test-out") => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Render:OutputRoot"]                       = outputRoot,
            ["Render:FfmpegPath"]                       = "ffmpeg",
            ["Render:Parallax2_5D:KenBurnsZoomStart"]  = "1.00",
            ["Render:Parallax2_5D:KenBurnsZoomEnd"]    = "1.08",
            ["Services:AssetFactory"]                   = "http://localhost:0",
        })
        .Build();

    private static RenderIR BuildIr()
    {
        // Build a real RenderIR via the Slice 6 compiler pipeline so this test
        // covers the end-to-end RenderIR → ffmpeg contract.
        var timelineCfg = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["Render:WidthPx"]           = "1920",
                ["Render:HeightPx"]          = "1080",
                ["Render:Fps"]               = "30",
                ["Render:Codec"]             = "h264",
                ["Render:Container"]         = "mp4",
                ["Timeline:IRSchemaVersion"] = "1.0",
            }).Build();

        var world = MakeWorld();
        var svc = new DefaultTimelineService(
            new DefaultTrackCompiler(new DefaultLaneAssigner(), new DefaultBeatSync(), new DefaultVisemeMapper()),
            new EmotionDrivenCameraPolicy(),
            new DefaultRenderIRCompiler(timelineCfg));
        return svc.Compile(world).Render;
    }

    private static WorldState MakeWorld()
    {
        var s1 = new Scene("s1", 0, "walk", 0, 4);
        var scenes = new[] { s1 };
        var beats  = new[] { new Beat("s1", 1.0, "b1") };
        var arc    = new[] { new EmotionArcPoint(0, EmotionTag.Joy, 0.8) };

        var reasoning = new ReasoningLayer(new Dictionary<string, SceneReasoning>
        {
            ["s1"] = new(
                Entities: new[] { new Entity("farmer-01", "character", "farmer") },
                Verbs:    new[] { new VerbEvent("farmer-01", "walk", 0.5, 2, "ease") },
                Environment: "village", Terrain: "soil",
                Weather: WeatherState.Clear, TimeOfDay: TimeOfDay.Morning,
                DominantEmotion: EmotionTag.Joy, Movement: MovementIntensity.Moderate,
                RequiresInteraction: false, RequiresPhysics: false),
        });

        var plan = new PlanLayer(new[]
        {
            new AssetPlanItem("farmer-01", "character", "farmer", "walk", null,
                new[] { "village" }, PlanItemState.Reuse, Guid.NewGuid(), 0.9),
            new AssetPlanItem("sky-bg", "environment", "sky", null, null,
                new[] { "sky", "bg" }, PlanItemState.Reuse, Guid.NewGuid(), 0.9),
            new AssetPlanItem("voice-hi", "voice", "v", null, null,
                Array.Empty<string>(), PlanItemState.Reuse, Guid.NewGuid(), 1.0),
        }, Array.Empty<DependencyEdge>(),
           new Dictionary<string, double>(), 0m, PlanStatus.Locked, DateTime.UtcNow);

        var assets = new AssetsLayer(new[]
        {
            new AssetResolution("farmer-01", Guid.NewGuid(), "/m/farmer.png", "h-f", 0.9, 0.9),
            new AssetResolution("sky-bg",    Guid.NewGuid(), "/m/sky.png",    "h-s", 0.9, 1.0),
            new AssetResolution("voice-hi",  Guid.NewGuid(), "/m/v.mp3",      "h-v", 1.0, 1.0),
        });

        return new WorldState(Guid.NewGuid(), 1, null, "w", DateTime.UtcNow,
            RenderMode.Slideshow,
            Script: new ScriptLayer(scenes, beats, arc),
            Reasoning: reasoning,
            Continuity: new ContinuityLayer(Array.Empty<SceneContinuityEdge>()),
            Plan: plan, Assets: assets);
    }

    // ─── FfmpegCommandBuilder ────────────────────────────────────────────────

    [Fact]
    public void Builder_ProducesCommandWithEveryInputMapped()
    {
        var b = new FfmpegCommandBuilder(Cfg(), new DefaultWorldSimOverlay());
        var ir = BuildIr();

        var plan = b.Build(ir, jobId: Guid.NewGuid());

        plan.Arguments.Should().Contain("-filter_complex");
        plan.Arguments.Count(a => a == "-i").Should().Be(ir.Inputs.Count);
        plan.OutputPath.Should().EndWith($".{ir.Output.Container}");
        plan.InputCount.Should().Be(ir.Inputs.Count);
        plan.LayerCount.Should().BeGreaterThan(0, "there should be at least one visual layer");
    }

    [Fact]
    public void Builder_EmitsZoompanKenBurnsForVisualLayers()
    {
        var b = new FfmpegCommandBuilder(Cfg(), new DefaultWorldSimOverlay());
        var plan = b.Build(BuildIr(), Guid.NewGuid());
        plan.FilterComplex.Should().Contain("zoompan");
        plan.FilterComplex.Should().Contain("scale=");
    }

    [Fact]
    public void Builder_LoopsImagesButNotAudio()
    {
        var b = new FfmpegCommandBuilder(Cfg(), new DefaultWorldSimOverlay());
        var plan = b.Build(BuildIr(), Guid.NewGuid());

        // -loop appears only for image inputs (2 of the 3 inputs).
        plan.Arguments.Count(a => a == "-loop").Should().Be(2);
    }

    [Fact]
    public void Builder_AddsAmixWhenMultipleAudio()
    {
        // Duplicate voice → two audio inputs → amix branch taken.
        var irBase = BuildIr();
        var extraVoice = new RenderInput("in_extra", "audio", "/m/v2.mp3", "h-v2");
        var ir = irBase with
        {
            Inputs = irBase.Inputs.Append(extraVoice).ToList(),
            Audio  = irBase.Audio with
            {
                VoiceInputIds = irBase.Audio.VoiceInputIds.Append("in_extra").ToList()
            }
        };

        var plan = new FfmpegCommandBuilder(Cfg(), new DefaultWorldSimOverlay()).Build(ir, Guid.NewGuid());
        plan.FilterComplex.Should().Contain("amix=inputs=");
    }

    [Fact]
    public void Builder_IsDeterministic_ForSameRenderIR()
    {
        var b  = new FfmpegCommandBuilder(Cfg(), new DefaultWorldSimOverlay());
        var ir = BuildIr();
        var id = Guid.NewGuid();
        var a = b.Build(ir, id);
        var c = b.Build(ir, id);
        a.Arguments.Should().Equal(c.Arguments);
        a.FilterComplex.Should().Be(c.FilterComplex);
    }

    [Fact]
    public void Builder_PicksCodecBasedOnOutput()
    {
        var b  = new FfmpegCommandBuilder(Cfg(), new DefaultWorldSimOverlay());
        var ir = BuildIr() with { Output = new RenderOutput(1920, 1080, 30, "h265", "mp4") };
        var plan = b.Build(ir, Guid.NewGuid());
        plan.Arguments.SkipWhile(a => a != "-c:v").Skip(1).First().Should().Be("libx265");
    }

    // ─── KAN-22 — BGM ducker + LUFS normaliser ───────────────────────────────

    private static RenderIR BuildIrWithMusic()
    {
        var ir = BuildIr();
        var music = new RenderInput("in_music", "audio", "/m/bgm.mp3", "h-bgm");
        return ir with
        {
            Inputs = ir.Inputs.Append(music).ToList(),
            Audio  = ir.Audio with { MusicInputId = "in_music" },
        };
    }

    [Fact]
    public void Builder_AppliesLoudnormToVoiceBus_AtMinus14Lufs()
    {
        var plan = new FfmpegCommandBuilder(Cfg(), new DefaultWorldSimOverlay())
            .Build(BuildIr(), Guid.NewGuid());

        plan.FilterComplex.Should().Contain("loudnorm=I=-14:TP=-1.5:LRA=11",
            "AcceptanceCheck #4a requires voice integrated loudness in [-16,-12] LUFS");
        plan.FilterComplex.Should().Contain("[vsum]");
        plan.FilterComplex.Should().Contain("[vnorm]");
    }

    [Fact]
    public void Builder_DucksMusicWithSidechainCompress_KeyedOffNormalisedVoice()
    {
        var plan = new FfmpegCommandBuilder(Cfg(), new DefaultWorldSimOverlay())
            .Build(BuildIrWithMusic(), Guid.NewGuid());

        plan.FilterComplex.Should().Contain("asplit=2[vmain][vref]");
        plan.FilterComplex.Should().Contain("sidechaincompress=",
            "AcceptanceCheck #4b requires BGM ≥ 9 dB below voice during speech");
        plan.FilterComplex.Should().Contain("[vref]");
        plan.FilterComplex.Should().Contain("[mduck]");
        plan.FilterComplex.Should().Contain("[vmain][mduck]amix=inputs=2");
    }

    [Fact]
    public void Builder_MusicOnlyMode_NormalisesAndDoesNotAttemptToDuck()
    {
        var ir = BuildIrWithMusic();
        ir = ir with { Audio = ir.Audio with { VoiceInputIds = Array.Empty<string>() } };

        var plan = new FfmpegCommandBuilder(Cfg(), new DefaultWorldSimOverlay())
            .Build(ir, Guid.NewGuid());

        plan.FilterComplex.Should().Contain("loudnorm=I=-14");
        plan.FilterComplex.Should().NotContain("sidechaincompress");
    }

    // ─── PreviewFrameRenderer ────────────────────────────────────────────────

    [Fact]
    public void Preview_PicksVisualLayerActiveAtGivenTime()
    {
        var preview = new FfmpegPreviewFrameRenderer(Cfg());
        var ir = BuildIr();

        var result = preview.Build(ir, Guid.NewGuid(), atMs: 1000);

        result.OutputPath.Should().EndWith(".png");
        result.Arguments.Should().Contain("-frames:v");
        result.Arguments.Should().Contain("-ss");
    }

    [Fact]
    public void Preview_HandlesOutOfRangeTime()
    {
        var preview = new FfmpegPreviewFrameRenderer(Cfg());
        var ir = BuildIr();
        var result = preview.Build(ir, Guid.NewGuid(), atMs: 1_000_000);
        result.Arguments.Should().NotBeEmpty("preview should fall back to first input");
    }

    // ─── RenderJobStore ──────────────────────────────────────────────────────

    [Fact]
    public void JobStore_UpdatesStatusMonotonically()
    {
        var store = new InMemoryRenderJobStore();
        var j = store.Create(Guid.NewGuid());
        store.Update(j.Id, x => x with { Status = RenderStatus.Running });
        store.Update(j.Id, x => x with { Status = RenderStatus.Succeeded, OutputPath = "/x.mp4" });
        var final = store.Get(j.Id);
        final!.Status.Should().Be(RenderStatus.Succeeded);
        final.OutputPath.Should().Be("/x.mp4");
    }

    // ─── CinematicRenderer end-to-end with stub runner ───────────────────────

    private sealed class StubRunner : IFfmpegRunner
    {
        public int ExitCode { get; init; } = 0;
        public int Calls { get; private set; }
        public IReadOnlyList<string>? LastArgs { get; private set; }
        public Task<FfmpegResult> RunAsync(IReadOnlyList<string> args, CancellationToken ct)
        {
            Calls++;
            LastArgs = args;
            return Task.FromResult(new FfmpegResult(ExitCode, "", "", TimeSpan.FromMilliseconds(5)));
        }
    }

    private sealed class CapturingFeedback : IPerformanceScoreClient
    {
        public List<PerformanceSignal> Signals { get; } = new();
        public Task SendAsync(PerformanceSignal signal, CancellationToken ct)
        {
            Signals.Add(signal);
            return Task.CompletedTask;
        }
    }

    [Fact]
    public async Task Renderer_SucceedsAndRecordsPerformanceFeedback()
    {
        var store    = new InMemoryRenderJobStore();
        var runner   = new StubRunner { ExitCode = 0 };
        var feedback = new CapturingFeedback();
        var renderer = new CinematicRenderer(
            new FfmpegCommandBuilder(Cfg(Path.Combine(Path.GetTempPath(), "bharat-render-test")), new DefaultWorldSimOverlay()),
            runner, store, feedback, NullLogger<CinematicRenderer>.Instance);

        var assetId = Guid.NewGuid();
        var req = new RenderRequest(Guid.NewGuid(), BuildIr(), new[] { assetId });

        var job = await renderer.RunAsync(req, CancellationToken.None);

        job.Status.Should().Be(RenderStatus.Succeeded);
        job.OutputPath.Should().NotBeNullOrEmpty();
        runner.Calls.Should().Be(1);
        feedback.Signals.Should().ContainSingle(s => s.AssetId == assetId && s.Reward == 1.0);
    }

    [Fact]
    public async Task Renderer_FailsAndRecordsZeroReward()
    {
        var store    = new InMemoryRenderJobStore();
        var runner   = new StubRunner { ExitCode = 1 };
        var feedback = new CapturingFeedback();
        var renderer = new CinematicRenderer(
            new FfmpegCommandBuilder(Cfg(Path.Combine(Path.GetTempPath(), "bharat-render-test")), new DefaultWorldSimOverlay()),
            runner, store, feedback, NullLogger<CinematicRenderer>.Instance);

        var assetId = Guid.NewGuid();
        var req = new RenderRequest(Guid.NewGuid(), BuildIr(), new[] { assetId });
        var job = await renderer.RunAsync(req, CancellationToken.None);

        job.Status.Should().Be(RenderStatus.Failed);
        feedback.Signals.Single().Reward.Should().Be(0.0);
    }

    [Fact]
    public async Task Renderer_SkipsFeedbackWhenNoAssetIdsProvided()
    {
        var store    = new InMemoryRenderJobStore();
        var runner   = new StubRunner();
        var feedback = new CapturingFeedback();
        var renderer = new CinematicRenderer(
            new FfmpegCommandBuilder(Cfg(Path.Combine(Path.GetTempPath(), "bharat-render-test")), new DefaultWorldSimOverlay()),
            runner, store, feedback, NullLogger<CinematicRenderer>.Instance);

        await renderer.RunAsync(new RenderRequest(Guid.NewGuid(), BuildIr(), null), default);
        feedback.Signals.Should().BeEmpty();
    }
}

