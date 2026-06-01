// Cinema OS Phase X · KAN-27/KAN-34 — FirstMovieCinematic3DDispatcher tests.
//
// REWIRED for KAN-34: the dispatcher now talks to BlenderWorker's HTTP
// composer at POST /api/blender/render/cinematic instead of the
// ffmpeg-only CinematicRenderService /api/render/render. The pipeline
// became synchronous (no status polling), so the stub is simpler.
//
// Drives the dispatcher with a stubbed gateway HttpMessageHandler that fakes:
//   • POST /api/env/build                  → JSON envelope {envId, templateBlendPath, ...}
//   • POST /api/blender/render/cinematic   → JSON {success, outputMp4Path, durationSec, costUsd, engineId}
// And a recording IFfmpegRunner that captures the audio mux args.

using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using OrchestratorService.Services.FirstMovie;
using SharedLibrary.Director;
using SharedLibrary.Models.World;
using Xunit;

namespace IntegrationTests.FirstMovie;

public sealed class FirstMovieCinematic3DDispatcherTests : IDisposable
{
    private readonly string _root;
    private readonly string _rigRoot;

    public FirstMovieCinematic3DDispatcherTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "kan34_" + Guid.NewGuid().ToString("N"));
        _rigRoot = Path.Combine(_root, "rigging");
        Directory.CreateDirectory(_rigRoot);
        File.WriteAllBytes(Path.Combine(_rigRoot, "krishna.rigged.blend"), new byte[] { 0x42, 0x4C, 0x45, 0x4E, 0x44 });
        File.WriteAllBytes(Path.Combine(_rigRoot, "arjuna.rigged.blend"),  new byte[] { 0x42, 0x4C, 0x45, 0x4E, 0x44 });
    }

    public void Dispose()
    {
        try { if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true); } catch { }
    }

    [Fact]
    public async Task Dispatch_HappyPath_Cinematic3D_WithVoice_CallsEnvBuildComposeAndMux()
    {
        var voice = WriteVoice("krishna.wav");
        var stub  = new GatewayStub(_root);
        var ff    = new RecordingFfmpegRunner();
        var sut   = NewDispatcher(stub, ff);
        var output = Path.Combine(_root, "shots", "b01.mp4");

        await sut.DispatchAsync(new Cinematic3DShotRequest(
            BeatId:          "b01",
            EnvironmentId:   "ashram",
            Characters:      new[] { "krishna", "arjuna" },
            VoicePath:       voice,
            DurationSec:     5.0,
            Camera:          CameraMove.OrbitLeft,
            Lens:            Lens.Standard35mm,
            Lighting:        "golden_hour",
            OutputPath:      output,
            IntermediateDir: Path.Combine(_root, "cinematic3d"),
            Engine:          ShotEngine.Cinematic3D), CancellationToken.None);

        // Pipeline: env build → blender compose. No status polling anymore.
        stub.Calls.Should().BeEquivalentTo(new[]
        {
            "POST /api/env/build",
            "POST /api/blender/render/cinematic",
        }, opts => opts.WithStrictOrdering());

        // Compose body shape.
        stub.LastComposeBody.Should().NotBeNull();
        using (var doc = JsonDocument.Parse(stub.LastComposeBody!))
        {
            var root = doc.RootElement;
            root.GetProperty("envBlendPath").GetString().Should().Be("/app/media/env/ashram/template.blend");
            var chars = root.GetProperty("characterBlendPaths").EnumerateArray().Select(e => e.GetString()).ToArray();
            chars.Should().HaveCount(2);
            chars[0].Should().EndWith("krishna.rigged.blend");
            chars[1].Should().EndWith("arjuna.rigged.blend");
            root.GetProperty("durationSec").GetDouble().Should().Be(5.0);
            root.GetProperty("lighting").GetString().Should().Be("golden_hour");
            root.GetProperty("cameraPreset").GetString().Should().Be("over-shoulder");
            root.GetProperty("lensMm").GetDouble().Should().Be(35.0);
            root.GetProperty("sourceJobId").GetString().Should().Be("b01");
        }

        ff.Invocations.Should().Be(1);
        ff.LastArgs.Should().Contain("-c:v").And.Contain("copy")
                            .And.Contain("-c:a").And.Contain("aac")
                            .And.Contain(voice);
        File.Exists(output).Should().BeTrue();
    }

    [Fact]
    public async Task Dispatch_HappyPath_NoVoice_MuxesSilentAudio_ToKeepConcatHappy()
    {
        var stub = new GatewayStub(_root);
        var ff   = new RecordingFfmpegRunner();
        var sut  = NewDispatcher(stub, ff);
        var output = Path.Combine(_root, "shots", "b04.mp4");

        await sut.DispatchAsync(NewRequest("b04", output, voice: null), CancellationToken.None);

        // KAN-34: even without a voice the dispatcher MUST mux an AAC silent
        // track so FirstMovieShotConcat's xfade/acrossfade graph has an audio
        // stream to consume. Asserting the silent-audio invocation locks that
        // contract in.
        ff.Invocations.Should().Be(1, "no voice still mux silent AAC so concat has an audio stream");
        ff.LastArgs.Should().Contain("anullsrc=channel_layout=mono:sample_rate=48000")
                            .And.Contain("-c:v").And.Contain("copy")
                            .And.Contain("-c:a").And.Contain("aac");
        File.Exists(output).Should().BeTrue();
    }

    [Fact]
    public async Task Dispatch_Throws_WhenComposeReportsFailure()
    {
        var stub = new GatewayStub(_root) { ComposeSuccess = false };
        var sut  = NewDispatcher(stub, new RecordingFfmpegRunner());
        var act = () => sut.DispatchAsync(NewRequest("b06", Path.Combine(_root, "x.mp4"), voice: null), CancellationToken.None);
        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task Dispatch_Throws_WhenEnvBuildFails()
    {
        var stub = new GatewayStub(_root) { EnvBuildStatus = HttpStatusCode.InternalServerError };
        var sut  = NewDispatcher(stub, new RecordingFfmpegRunner());
        var act = () => sut.DispatchAsync(NewRequest("b07", Path.Combine(_root, "x.mp4"), voice: null), CancellationToken.None);
        var ex = await act.Should().ThrowAsync<InvalidOperationException>();
        ex.Which.Message.Should().Contain("EnvironmentFactory").And.Contain("500");
    }

    [Fact]
    public async Task Dispatch_Throws_WhenComposeHttpFails()
    {
        var stub = new GatewayStub(_root) { ComposeStatus = HttpStatusCode.BadGateway };
        var sut  = NewDispatcher(stub, new RecordingFfmpegRunner());
        var act = () => sut.DispatchAsync(NewRequest("b08", Path.Combine(_root, "x.mp4"), voice: null), CancellationToken.None);
        var ex = await act.Should().ThrowAsync<InvalidOperationException>();
        ex.Which.Message.Should().Contain("BlenderWorker compose").And.Contain("502");
    }

    [Fact]
    public async Task Dispatch_Throws_WhenRiggedBlendMissing()
    {
        var sut = NewDispatcher(new GatewayStub(_root), new RecordingFfmpegRunner());
        var act = () => sut.DispatchAsync(new Cinematic3DShotRequest(
            BeatId:          "x",
            EnvironmentId:   "ashram",
            Characters:      new[] { "krishna", "missing_character" },
            VoicePath:       null,
            DurationSec:     1,
            Camera:          CameraMove.Static,
            Lens:            Lens.Standard35mm,
            Lighting:        "natural",
            OutputPath:      Path.Combine(_root, "x.mp4"),
            IntermediateDir: _root,
            Engine:          ShotEngine.Cinematic3D), CancellationToken.None);
        var ex = await act.Should().ThrowAsync<FileNotFoundException>();
        ex.Which.Message.Should().Contain("missing_character").And.Contain("KAN-27");
    }

    [Fact]
    public async Task Dispatch_Throws_WhenEnvironmentIdMissing()
    {
        var sut = NewDispatcher(new GatewayStub(_root), new RecordingFfmpegRunner());
        var act = () => sut.DispatchAsync(new Cinematic3DShotRequest(
            BeatId:          "x",
            EnvironmentId:   null,
            Characters:      new[] { "krishna" },
            VoicePath:       null,
            DurationSec:     1,
            Camera:          CameraMove.Static,
            Lens:            Lens.Standard35mm,
            Lighting:        "natural",
            OutputPath:      Path.Combine(_root, "x.mp4"),
            IntermediateDir: _root,
            Engine:          ShotEngine.Cinematic3D), CancellationToken.None);
        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task Dispatch_Throws_WhenCharactersEmpty()
    {
        var sut = NewDispatcher(new GatewayStub(_root), new RecordingFfmpegRunner());
        var act = () => sut.DispatchAsync(new Cinematic3DShotRequest(
            BeatId:          "x",
            EnvironmentId:   "ashram",
            Characters:      Array.Empty<string>(),
            VoicePath:       null,
            DurationSec:     1,
            Camera:          CameraMove.Static,
            Lens:            Lens.Standard35mm,
            Lighting:        "natural",
            OutputPath:      Path.Combine(_root, "x.mp4"),
            IntermediateDir: _root,
            Engine:          ShotEngine.Cinematic3D), CancellationToken.None);
        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task Dispatch_Throws_OnUnsupportedEngine()
    {
        var sut = NewDispatcher(new GatewayStub(_root), new RecordingFfmpegRunner());
        var act = () => sut.DispatchAsync(new Cinematic3DShotRequest(
            BeatId:          "x",
            EnvironmentId:   "ashram",
            Characters:      new[] { "krishna" },
            VoicePath:       null,
            DurationSec:     1,
            Camera:          CameraMove.Static,
            Lens:            Lens.Standard35mm,
            Lighting:        "natural",
            OutputPath:      Path.Combine(_root, "x.mp4"),
            IntermediateDir: _root,
            Engine:          ShotEngine.Parallax2_5D), CancellationToken.None);
        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public void CameraPreset_AndLensMm_AreDeterministic()
    {
        FirstMovieCinematic3DDispatcher.CameraPreset(CameraMove.OrbitLeft).Should().Be("over-shoulder");
        FirstMovieCinematic3DDispatcher.CameraPreset(CameraMove.Static).Should().Be("establishing");
        FirstMovieCinematic3DDispatcher.CameraPreset(CameraMove.Crane).Should().Be("low-angle");
        FirstMovieCinematic3DDispatcher.LensMm(Lens.Wide24mm).Should().Be(24.0);
        FirstMovieCinematic3DDispatcher.LensMm(Lens.Standard35mm).Should().Be(35.0);
        FirstMovieCinematic3DDispatcher.LensMm(Lens.Tele85mm).Should().Be(85.0);
    }

    // ── fixtures ─────────────────────────────────────────────────────────

    private FirstMovieCinematic3DDispatcher NewDispatcher(GatewayStub stub, RecordingFfmpegRunner ff)
    {
        var http = new HttpClient(stub) { BaseAddress = new Uri("http://gateway.test/") };
        var opts = Options.Create(new FirstMovieOptions
        {
            OutputRoot        = _root,
            GatewayBaseUrl    = "http://gateway.test/",
            RiggingAssetsRoot = _rigRoot
        });
        return new FirstMovieCinematic3DDispatcher(http, ff, opts, NullLogger<FirstMovieCinematic3DDispatcher>.Instance);
    }

    private Cinematic3DShotRequest NewRequest(string beatId, string output, string? voice) => new(
        BeatId:          beatId,
        EnvironmentId:   "ashram",
        Characters:      new[] { "krishna" },
        VoicePath:       voice,
        DurationSec:     3.0,
        Camera:          CameraMove.PushIn,
        Lens:            Lens.Standard35mm,
        Lighting:        "natural",
        OutputPath:      output,
        IntermediateDir: Path.Combine(_root, "cinematic3d"),
        Engine:          ShotEngine.Cinematic3D);

    private string WriteVoice(string name)
    {
        var p = Path.Combine(_root, name);
        File.WriteAllBytes(p, Encoding.ASCII.GetBytes("RIFFstubWAV"));
        return p;
    }

    private sealed class RecordingFfmpegRunner : IFfmpegRunner
    {
        public int Invocations { get; private set; }
        public IReadOnlyList<string>? LastArgs { get; private set; }

        public Task RunAsync(IReadOnlyList<string> arguments, CancellationToken ct)
        {
            Invocations++;
            LastArgs = arguments;
            var target = arguments[arguments.Count - 1];
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.WriteAllBytes(target, Encoding.ASCII.GetBytes("MUXED-MP4"));
            return Task.CompletedTask;
        }
    }

    private sealed class GatewayStub : HttpMessageHandler
    {
        public HttpStatusCode EnvBuildStatus  { get; set; } = HttpStatusCode.OK;
        public HttpStatusCode ComposeStatus   { get; set; } = HttpStatusCode.OK;
        public bool           ComposeSuccess  { get; set; } = true;
        public List<string>   Calls { get; }                = new();
        public string?        LastComposeBody { get; private set; }

        public static readonly byte[] ComposePayload = Encoding.ASCII.GetBytes("BLENDER-MP4-BYTES");

        private readonly string _root;

        public GatewayStub(string root) { _root = root; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var path = request.RequestUri!.AbsolutePath;
            Calls.Add($"{request.Method} {path}");

            if (request.Method == HttpMethod.Post && path == "/api/env/build")
            {
                if (EnvBuildStatus != HttpStatusCode.OK)
                    return new HttpResponseMessage(EnvBuildStatus) { Content = new StringContent("env-down") };
                return JsonOk(new
                {
                    envId = "ashram",
                    templateBlendPath = "/app/media/env/ashram/template.blend",
                    thumbnailPath = "/app/media/env/ashram/thumbnail.png",
                    durationSec = 12.5
                });
            }
            if (request.Method == HttpMethod.Post && path == "/api/blender/render/cinematic")
            {
                LastComposeBody = request.Content is null ? null : await request.Content.ReadAsStringAsync(ct);
                if (ComposeStatus != HttpStatusCode.OK)
                    return new HttpResponseMessage(ComposeStatus) { Content = new StringContent("compose-down") };

                var outPath = Path.Combine(_root, "compose-out", $"{Guid.NewGuid():N}.mp4");
                Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);
                File.WriteAllBytes(outPath, ComposePayload);
                return JsonOk(new
                {
                    success      = ComposeSuccess,
                    outputMp4Path = outPath,
                    durationSec   = 4.2,
                    costUsd       = 0.0058,
                    engineId      = "blender-cinematic-compose-v1",
                });
            }
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        }

        private static HttpResponseMessage JsonOk(object body) =>
            new(HttpStatusCode.OK) { Content = JsonContent.Create(body) };
    }
}
