// Cinema OS Phase X · KAN-28 (Story 2) — FirstMovieParallaxDispatcher tests.
//
// Drives the dispatcher with a stubbed gateway HttpMessageHandler that
// fakes:
//   • POST /api/layersplit/split/json → JSON layers envelope (3 RGBA bands)
//   • POST /api/parallax/compose      → binary "MP4-PAYLOAD" stream
// And a recording IFfmpegRunner that captures mux args + writes the .tmp
// output. Asserts:
//   • LayerSplit + Composer are both called (in order).
//   • Composer JSON body carries layers + camera + duration.
//   • Camera kind/amount maps the CameraMove enum correctly.
//   • Slideshow flattens to amount=0.
//   • With voice supplied → ffmpeg mux invoked + final mp4 contains muxed
//     bytes.
//   • Without voice → composer output is the final mp4 (no ffmpeg call).
//   • LayerSplit failure → InvalidOperationException with HTTP detail.
//   • Composer failure → InvalidOperationException with HTTP detail.
//   • Missing keyframe → FileNotFoundException.
//   • Wrong engine (Cinematic3D) → ArgumentException.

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

public sealed class FirstMovieParallaxDispatcherTests : IDisposable
{
    private readonly string _root;
    private readonly string _keyframe;

    public FirstMovieParallaxDispatcherTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "kan28_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
        _keyframe = Path.Combine(_root, "keyframe.png");
        File.WriteAllBytes(_keyframe, new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A });
    }

    public void Dispose()
    {
        try { if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true); } catch { }
    }

    [Fact]
    public async Task Dispatch_HappyPath_Parallax2_5D_WithVoice_CallsLayerSplitComposerAndMux()
    {
        var voice = WriteVoice("krishna.wav");
        var stub  = new GatewayStub();
        var ff    = new RecordingFfmpegRunner();
        var sut   = NewDispatcher(stub, ff);
        var output = Path.Combine(_root, "shots", "b01.mp4");

        await sut.DispatchAsync(new ParallaxShotRequest(
            BeatId: "b01", KeyframePath: _keyframe, VoicePath: voice,
            DurationSec: 4.5, Camera: CameraMove.PushIn,
            OutputPath: output, IntermediateDir: Path.Combine(_root, "parallax"),
            Engine: ShotEngine.Parallax2_5D), CancellationToken.None);

        // Pipeline order: split → compose → mux.
        stub.Calls.Should().BeEquivalentTo(new[] {
            "POST /api/layersplit/split/json",
            "POST /api/parallax/compose"
        }, opts => opts.WithStrictOrdering());

        // Composer body carries layers + camera + duration.
        stub.LastComposerBody.Should().NotBeNull();
        using (var doc = JsonDocument.Parse(stub.LastComposerBody!))
        {
            var root = doc.RootElement;
            root.GetProperty("durationSec").GetDouble().Should().Be(4.5);
            root.GetProperty("camera").GetProperty("kind").GetString().Should().Be("pushIn");
            root.GetProperty("camera").GetProperty("amount").GetDouble().Should().Be(0.40);
            root.GetProperty("layers").GetArrayLength().Should().Be(3);
        }

        // ffmpeg invoked once with mux args.
        ff.Invocations.Should().Be(1);
        ff.LastArgs.Should().Contain("-c:v").And.Contain("copy")
                            .And.Contain("-c:a").And.Contain("aac")
                            .And.Contain(voice);
        File.Exists(output).Should().BeTrue();
    }

    [Fact]
    public async Task Dispatch_HappyPath_Parallax2_5D_NoVoice_SkipsMux_AndUsesComposerOutput()
    {
        var stub = new GatewayStub();
        var ff   = new RecordingFfmpegRunner();
        var sut  = NewDispatcher(stub, ff);
        var output = Path.Combine(_root, "shots", "b04.mp4");

        await sut.DispatchAsync(new ParallaxShotRequest(
            BeatId: "b04", KeyframePath: _keyframe, VoicePath: null,
            DurationSec: 6, Camera: CameraMove.PullOut,
            OutputPath: output, IntermediateDir: Path.Combine(_root, "parallax"),
            Engine: ShotEngine.Parallax2_5D), CancellationToken.None);

        ff.Invocations.Should().Be(0, "no voice means no audio mux");
        File.Exists(output).Should().BeTrue();
        // Final mp4 = silent composer payload, byte-for-byte.
        File.ReadAllBytes(output).Should().Equal(GatewayStub.ComposerPayload);
    }

    [Fact]
    public async Task Dispatch_Slideshow_FlattensCameraToAmount0()
    {
        var stub = new GatewayStub();
        var sut  = NewDispatcher(stub, new RecordingFfmpegRunner());
        await sut.DispatchAsync(new ParallaxShotRequest(
            BeatId: "b02", KeyframePath: _keyframe, VoicePath: null,
            DurationSec: 3, Camera: CameraMove.PushIn,
            OutputPath: Path.Combine(_root, "shots", "b02.mp4"),
            IntermediateDir: Path.Combine(_root, "parallax"),
            Engine: ShotEngine.Slideshow), CancellationToken.None);

        using var doc = JsonDocument.Parse(stub.LastComposerBody!);
        doc.RootElement.GetProperty("camera").GetProperty("amount").GetDouble().Should().Be(0.0,
            "slideshow flattens to a still-frame mp4");
    }

    [Theory]
    [InlineData(CameraMove.Static,     "pushIn",  0.05)]
    [InlineData(CameraMove.PushIn,     "pushIn",  0.40)]
    [InlineData(CameraMove.PullOut,    "pullOut", 0.40)]
    [InlineData(CameraMove.PanLeft,    "panLeft", 0.40)]
    [InlineData(CameraMove.PanRight,   "panRight",0.40)]
    [InlineData(CameraMove.OrbitLeft,  "panLeft", 0.60)]
    [InlineData(CameraMove.OrbitRight, "panRight",0.60)]
    [InlineData(CameraMove.Crane,      "pushIn",  0.50)]
    [InlineData(CameraMove.Handheld,   "pushIn",  0.30)]
    public void MapCamera_DegradesHonestly_ForEveryCameraMove(CameraMove move, string expectedKind, double expectedAmount)
    {
        var (kind, amount) = FirstMovieParallaxDispatcher.MapCamera(move, ShotEngine.Parallax2_5D);
        kind.Should().Be(expectedKind);
        amount.Should().Be(expectedAmount);
    }

    [Fact]
    public async Task Dispatch_Throws_WhenLayerSplitFails()
    {
        var stub = new GatewayStub { LayerSplitStatus = HttpStatusCode.InternalServerError };
        var sut  = NewDispatcher(stub, new RecordingFfmpegRunner());
        var act = () => sut.DispatchAsync(new ParallaxShotRequest(
            BeatId: "x", KeyframePath: _keyframe, VoicePath: null,
            DurationSec: 1, Camera: CameraMove.Static,
            OutputPath: Path.Combine(_root, "x.mp4"),
            IntermediateDir: _root, Engine: ShotEngine.Parallax2_5D), CancellationToken.None);
        var ex = await act.Should().ThrowAsync<InvalidOperationException>();
        ex.Which.Message.Should().Contain("LayerSplit").And.Contain("500");
    }

    [Fact]
    public async Task Dispatch_Throws_WhenComposerFails()
    {
        var stub = new GatewayStub { ComposerStatus = HttpStatusCode.BadGateway };
        var sut  = NewDispatcher(stub, new RecordingFfmpegRunner());
        var act = () => sut.DispatchAsync(new ParallaxShotRequest(
            BeatId: "x", KeyframePath: _keyframe, VoicePath: null,
            DurationSec: 1, Camera: CameraMove.Static,
            OutputPath: Path.Combine(_root, "x.mp4"),
            IntermediateDir: _root, Engine: ShotEngine.Parallax2_5D), CancellationToken.None);
        var ex = await act.Should().ThrowAsync<InvalidOperationException>();
        ex.Which.Message.Should().Contain("ParallaxComposer").And.Contain("502");
    }

    [Fact]
    public async Task Dispatch_Throws_WhenKeyframeMissing()
    {
        var sut = NewDispatcher(new GatewayStub(), new RecordingFfmpegRunner());
        var act = () => sut.DispatchAsync(new ParallaxShotRequest(
            BeatId: "x", KeyframePath: Path.Combine(_root, "missing.png"),
            VoicePath: null, DurationSec: 1, Camera: CameraMove.Static,
            OutputPath: Path.Combine(_root, "x.mp4"),
            IntermediateDir: _root, Engine: ShotEngine.Parallax2_5D), CancellationToken.None);
        await act.Should().ThrowAsync<FileNotFoundException>();
    }

    [Fact]
    public async Task Dispatch_Throws_OnUnsupportedEngine()
    {
        var sut = NewDispatcher(new GatewayStub(), new RecordingFfmpegRunner());
        var act = () => sut.DispatchAsync(new ParallaxShotRequest(
            BeatId: "x", KeyframePath: _keyframe, VoicePath: null,
            DurationSec: 1, Camera: CameraMove.Static,
            OutputPath: Path.Combine(_root, "x.mp4"),
            IntermediateDir: _root, Engine: ShotEngine.Cinematic3D), CancellationToken.None);
        await act.Should().ThrowAsync<ArgumentException>();
    }

    // ── fixtures ─────────────────────────────────────────────────────────

    private FirstMovieParallaxDispatcher NewDispatcher(GatewayStub stub, RecordingFfmpegRunner ff)
    {
        var http = new HttpClient(stub) { BaseAddress = new Uri("http://gateway.test/") };
        return new FirstMovieParallaxDispatcher(http, ff, NullLogger<FirstMovieParallaxDispatcher>.Instance);
    }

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
            // Last arg is the .tmp output path — write a placeholder so File.Move succeeds.
            var target = arguments[arguments.Count - 1];
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.WriteAllBytes(target, Encoding.ASCII.GetBytes("MUXED-MP4"));
            return Task.CompletedTask;
        }
    }

    private sealed class GatewayStub : HttpMessageHandler
    {
        public HttpStatusCode LayerSplitStatus { get; set; } = HttpStatusCode.OK;
        public HttpStatusCode ComposerStatus   { get; set; } = HttpStatusCode.OK;
        public List<string> Calls { get; } = new();
        public string? LastComposerBody { get; private set; }

        public static readonly byte[] ComposerPayload = Encoding.ASCII.GetBytes("COMPOSER-MP4-BYTES");

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var path = request.RequestUri!.AbsolutePath;
            Calls.Add($"{request.Method} {path}");

            if (request.Method == HttpMethod.Post && path == "/api/layersplit/split/json")
            {
                if (LayerSplitStatus != HttpStatusCode.OK)
                    return new HttpResponseMessage(LayerSplitStatus) { Content = new StringContent("split-down") };
                return JsonOk(new
                {
                    numLayers = 3,
                    layers = new[]
                    {
                        new { index = 0, parallaxFactor = 1.0, pngBase64 = "AAAA", width = 1920, height = 1080 },
                        new { index = 1, parallaxFactor = 1.4, pngBase64 = "BBBB", width = 1920, height = 1080 },
                        new { index = 2, parallaxFactor = 1.8, pngBase64 = "CCCC", width = 1920, height = 1080 }
                    }
                });
            }
            if (request.Method == HttpMethod.Post && path == "/api/parallax/compose")
            {
                LastComposerBody = request.Content is null ? null : await request.Content.ReadAsStringAsync(ct);
                if (ComposerStatus != HttpStatusCode.OK)
                    return new HttpResponseMessage(ComposerStatus) { Content = new StringContent("composer-down") };
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new ByteArrayContent(ComposerPayload)
                };
            }
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        }

        private static HttpResponseMessage JsonOk(object body) =>
            new(HttpStatusCode.OK) { Content = JsonContent.Create(body) };
    }
}
