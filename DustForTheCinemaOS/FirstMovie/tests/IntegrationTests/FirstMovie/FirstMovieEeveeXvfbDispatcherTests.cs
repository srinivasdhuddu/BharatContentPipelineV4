// Tier-C · Phase C3 — FirstMovieEeveeXvfbDispatcher smoke unit tests.
//
// Reason-trace namespace under test: tierc.eevee.dispatch.<axis>
//
// "Smoke unit" per the lock plan = no real Blender. We stub the gateway
// HTTP handler and a recording IFfmpegRunner. The gate proves:
//   * Happy path: dispatcher posts to /api/blender/render/eevee-xvfb with
//     correct body shape (HdriEnvPath + characterBlendPaths).
//   * Engine guard: refuses any ShotEngine other than Eevee3D.
//   * HDRI guard: refuses empty HdriEnvPath (Tier-C asset-ledger contract).
//   * Characters guard: refuses empty CharacterBlendPaths.
//   * Worker failure: surfaces non-2xx as InvalidOperationException.
//   * Worker success=false: surfaces as InvalidOperationException
//     (no silent degrade).
//   * No-voice path: emits silent AAC audio mux (Tier-C concat needs a
//     stream on every shot).
//
// Out of scope (these are gated by C7 with real Blender):
//   * EGL / xvfb behaviour
//   * EEVEE-Next engine refusal in the Python entrypoint
//   * Real mp4 byte verification

using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using OrchestratorService.Services.FirstMovie;
using SharedLibrary.Director;
using Xunit;

namespace IntegrationTests.FirstMovie;

public sealed class FirstMovieEeveeXvfbDispatcherTests : IDisposable
{
    private const string Ns = "tierc.eevee.dispatch";

    private readonly string _root;
    private readonly string _hdri;
    private readonly string _char1;
    private readonly string _char2;

    public FirstMovieEeveeXvfbDispatcherTests()
    {
        _root  = Path.Combine(Path.GetTempPath(), "tierc_c3_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
        _hdri  = WriteFixture("kurukshetra_dawn_2k.hdr",  new byte[] { 0x23, 0x3F, 0x52, 0x41, 0x44 });
        _char1 = WriteFixture("krishna.rigged.blend",     new byte[] { 0x42, 0x4C, 0x45, 0x4E, 0x44 });
        _char2 = WriteFixture("arjuna.rigged.blend",      new byte[] { 0x42, 0x4C, 0x45, 0x4E, 0x44 });
    }

    public void Dispose()
    {
        try { if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true); } catch { }
    }

    [Fact]
    public async Task Dispatch_HappyPath_Eevee3D_NoVoice_PostsCorrectBodyAndMuxesSilentAudio()
    {
        var stub = new GatewayStub(_root);
        var ff   = new RecordingFfmpegRunner();
        var sut  = NewDispatcher(stub, ff);
        var output = Path.Combine(_root, "shots", "b01.mp4");

        await sut.DispatchAsync(new EeveeXvfbShotRequest(
            BeatId:               "b01",
            CharacterBlendPaths:  new[] { _char1, _char2 },
            HdriEnvPath:          _hdri,
            VoicePath:            null,
            DurationSec:          5.0,
            Camera:               CameraMove.OrbitLeft,
            Lens:                 Lens.Standard35mm,
            Lighting:             "golden_hour",
            OutputPath:           output,
            IntermediateDir:      Path.Combine(_root, "eevee_xvfb"),
            Engine:               ShotEngine.Eevee3D), CancellationToken.None);

        stub.Calls.Should().BeEquivalentTo(
            new[] { "POST /api/blender/render/eevee-xvfb" },
            opts => opts.WithStrictOrdering(),
            $"[{Ns}.smoke] only the xvfb worker endpoint should be hit");

        stub.LastBody.Should().NotBeNull();
        using (var doc = JsonDocument.Parse(stub.LastBody!))
        {
            var r = doc.RootElement;
            r.GetProperty("sourceJobId").GetString().Should().Be("b01");
            r.GetProperty("hdriEnvPath").GetString().Should().Be(_hdri);
            var chars = r.GetProperty("characterBlendPaths").EnumerateArray()
                         .Select(e => e.GetString()).ToArray();
            chars.Should().BeEquivalentTo(new[] { _char1, _char2 });
            r.GetProperty("durationSec").GetDouble().Should().Be(5.0);
            r.GetProperty("lighting").GetString().Should().Be("golden_hour");
            r.GetProperty("cameraPreset").GetString().Should().Be("over-shoulder");
            r.GetProperty("lensMm").GetDouble().Should().Be(35.0);
            r.GetProperty("engine").GetString().Should().Be(
                "BLENDER_EEVEE_NEXT",
                $"[{Ns}.engine] dispatcher MUST pin EEVEE-Next on every request");
        }

        // No-voice path → silent AAC mux must run (Tier-C concat needs audio).
        ff.Invocations.Should().Be(1, $"[{Ns}.mux] silent AAC mux is mandatory");
        ff.LastArgs.Should().Contain("anullsrc=channel_layout=mono:sample_rate=48000")
                            .And.Contain("aac");
        File.Exists(output).Should().BeTrue();
    }

    [Fact]
    public async Task Dispatch_HappyPath_WithVoice_MuxesRealAudio()
    {
        var voice  = WriteFixture("krishna.wav", Encoding.ASCII.GetBytes("RIFFstubWAV"));
        var stub   = new GatewayStub(_root);
        var ff     = new RecordingFfmpegRunner();
        var sut    = NewDispatcher(stub, ff);
        var output = Path.Combine(_root, "shots", "b02.mp4");

        await sut.DispatchAsync(NewRequest("b02", output, voice), CancellationToken.None);

        ff.Invocations.Should().Be(1);
        ff.LastArgs.Should().Contain(voice).And.Contain("aac")
                            .And.NotContain("anullsrc=channel_layout=mono:sample_rate=48000");
        File.Exists(output).Should().BeTrue();
    }

    [Fact]
    public async Task Dispatch_Throws_OnUnsupportedEngine()
    {
        var sut = NewDispatcher(new GatewayStub(_root), new RecordingFfmpegRunner());
        var act = () => sut.DispatchAsync(new EeveeXvfbShotRequest(
            BeatId:              "x",
            CharacterBlendPaths: new[] { _char1 },
            HdriEnvPath:         _hdri,
            VoicePath:           null,
            DurationSec:         1,
            Camera:              CameraMove.Static,
            Lens:                Lens.Standard35mm,
            Lighting:            "natural",
            OutputPath:          Path.Combine(_root, "x.mp4"),
            IntermediateDir:     _root,
            Engine:              ShotEngine.Cinematic3D), CancellationToken.None);
        var ex = await act.Should().ThrowAsync<ArgumentException>();
        ex.Which.Message.Should().Contain($"[{Ns}.engine]");
    }

    [Fact]
    public async Task Dispatch_Throws_WhenCharactersEmpty()
    {
        var sut = NewDispatcher(new GatewayStub(_root), new RecordingFfmpegRunner());
        var act = () => sut.DispatchAsync(new EeveeXvfbShotRequest(
            BeatId:              "x",
            CharacterBlendPaths: Array.Empty<string>(),
            HdriEnvPath:         _hdri,
            VoicePath:           null,
            DurationSec:         1,
            Camera:              CameraMove.Static,
            Lens:                Lens.Standard35mm,
            Lighting:            "natural",
            OutputPath:          Path.Combine(_root, "x.mp4"),
            IntermediateDir:     _root,
            Engine:              ShotEngine.Eevee3D), CancellationToken.None);
        var ex = await act.Should().ThrowAsync<ArgumentException>();
        ex.Which.Message.Should().Contain($"[{Ns}.characters]");
    }

    [Fact]
    public async Task Dispatch_Throws_WhenHdriEnvPathEmpty()
    {
        var sut = NewDispatcher(new GatewayStub(_root), new RecordingFfmpegRunner());
        var act = () => sut.DispatchAsync(new EeveeXvfbShotRequest(
            BeatId:              "x",
            CharacterBlendPaths: new[] { _char1 },
            HdriEnvPath:         "   ",
            VoicePath:           null,
            DurationSec:         1,
            Camera:              CameraMove.Static,
            Lens:                Lens.Standard35mm,
            Lighting:            "natural",
            OutputPath:          Path.Combine(_root, "x.mp4"),
            IntermediateDir:     _root,
            Engine:              ShotEngine.Eevee3D), CancellationToken.None);
        var ex = await act.Should().ThrowAsync<ArgumentException>();
        ex.Which.Message.Should().Contain($"[{Ns}.hdri]");
    }

    [Fact]
    public async Task Dispatch_Throws_WhenWorkerHttpFails()
    {
        var stub = new GatewayStub(_root) { Status = HttpStatusCode.BadGateway };
        var sut  = NewDispatcher(stub, new RecordingFfmpegRunner());
        var act  = () => sut.DispatchAsync(NewRequest("b09", Path.Combine(_root, "x.mp4"), null), CancellationToken.None);
        var ex   = await act.Should().ThrowAsync<InvalidOperationException>();
        ex.Which.Message.Should().Contain($"[{Ns}.worker]").And.Contain("502");
    }

    [Fact]
    public async Task Dispatch_Throws_WhenWorkerReportsSuccessFalse()
    {
        var stub = new GatewayStub(_root) { Success = false };
        var sut  = NewDispatcher(stub, new RecordingFfmpegRunner());
        var act  = () => sut.DispatchAsync(NewRequest("b10", Path.Combine(_root, "x.mp4"), null), CancellationToken.None);
        var ex   = await act.Should().ThrowAsync<InvalidOperationException>();
        ex.Which.Message.Should().Contain($"[{Ns}.worker]").And.Contain("success=false");
    }

    [Fact]
    public void Presets_AreDeterministic()
    {
        FirstMovieEeveeXvfbDispatcher.CameraPreset(CameraMove.OrbitLeft).Should().Be("over-shoulder");
        FirstMovieEeveeXvfbDispatcher.CameraPreset(CameraMove.Static).Should().Be("establishing");
        FirstMovieEeveeXvfbDispatcher.CameraPreset(CameraMove.Crane).Should().Be("low-angle");
        FirstMovieEeveeXvfbDispatcher.LensMm(Lens.Wide24mm).Should().Be(24.0);
        FirstMovieEeveeXvfbDispatcher.LensMm(Lens.Standard35mm).Should().Be(35.0);
        FirstMovieEeveeXvfbDispatcher.LensMm(Lens.Tele85mm).Should().Be(85.0);
    }

    // ── fixtures ─────────────────────────────────────────────────────────

    private FirstMovieEeveeXvfbDispatcher NewDispatcher(GatewayStub stub, RecordingFfmpegRunner ff)
    {
        var http = new HttpClient(stub) { BaseAddress = new Uri("http://gateway.test/") };
        return new FirstMovieEeveeXvfbDispatcher(http, ff, NullLogger<FirstMovieEeveeXvfbDispatcher>.Instance);
    }

    private EeveeXvfbShotRequest NewRequest(string beatId, string output, string? voice) => new(
        BeatId:              beatId,
        CharacterBlendPaths: new[] { _char1 },
        HdriEnvPath:         _hdri,
        VoicePath:           voice,
        DurationSec:         3.0,
        Camera:              CameraMove.PushIn,
        Lens:                Lens.Standard35mm,
        Lighting:            "natural",
        OutputPath:          output,
        IntermediateDir:     Path.Combine(_root, "eevee_xvfb"),
        Engine:              ShotEngine.Eevee3D);

    private string WriteFixture(string name, byte[] bytes)
    {
        var p = Path.Combine(_root, name);
        File.WriteAllBytes(p, bytes);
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
        public HttpStatusCode Status   { get; set; } = HttpStatusCode.OK;
        public bool           Success  { get; set; } = true;
        public List<string>   Calls    { get; }      = new();
        public string?        LastBody { get; private set; }

        public static readonly byte[] WorkerPayload = Encoding.ASCII.GetBytes("EEVEE-MP4-BYTES");

        private readonly string _root;

        public GatewayStub(string root) { _root = root; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var path = request.RequestUri!.AbsolutePath;
            Calls.Add($"{request.Method} {path}");

            if (request.Method == HttpMethod.Post && path == "/api/blender/render/eevee-xvfb")
            {
                LastBody = request.Content is null ? null : await request.Content.ReadAsStringAsync(ct);
                if (Status != HttpStatusCode.OK)
                    return new HttpResponseMessage(Status) { Content = new StringContent("worker-down") };

                var outPath = Path.Combine(_root, "worker-out", $"{Guid.NewGuid():N}.mp4");
                Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);
                File.WriteAllBytes(outPath, WorkerPayload);
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(new
                    {
                        success      = Success,
                        outputMp4Path = outPath,
                        durationSec   = 4.2,
                        costUsd       = 0.0058,
                        engineId      = "blender-eevee-next-xvfb-v1",
                    })
                };
            }
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        }
    }
}
