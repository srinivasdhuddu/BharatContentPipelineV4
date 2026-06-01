// Cinema OS Phase X · KAN-30 (Story 4) — FirstMovieTalkingCharacter3DDispatcher tests.
//
// Drives the dispatcher with a stubbed gateway HttpMessageHandler that fakes
// POST /api/lipsync/3d (the CinematicRender facade) returning a baked mp4
// path on disk, optional drift, and 422/500 failure modes.
//
// Asserts:
//   • Happy-path: rigged blend resolved → POST /api/lipsync/3d → mp4 lands.
//   • Drift below soft threshold → qc=ok.
//   • Drift between soft (60 ms) and hard (server) threshold → qc=warning.
//   • Server hard gate (HTTP 422) → InvalidOperationException, no fallback.
//   • Backend down (HTTP 500) → InvalidOperationException with status code.
//   • Missing rigged blend → FileNotFoundException with KAN-30 hint.
//   • Missing voice → ArgumentException (TC3D is dialogue-only).
//   • Voice file not on disk → FileNotFoundException.
//   • Empty CharacterId → ArgumentException.
//   • Wrong engine (Cinematic3D) → ArgumentException.
//   • LipSync3DRequest body shape: characterId, rigBlendPath, audioPath,
//     riggingServiceUrl, render=true.

using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using OrchestratorService.Services.FirstMovie;
using SharedLibrary.Director;
using Xunit;

namespace IntegrationTests.FirstMovie;

public sealed class FirstMovieTalkingCharacter3DDispatcherTests : IDisposable
{
    private readonly string _root;
    private readonly string _rigRoot;

    public FirstMovieTalkingCharacter3DDispatcherTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "kan30_" + Guid.NewGuid().ToString("N"));
        _rigRoot = Path.Combine(_root, "rigging");
        Directory.CreateDirectory(_rigRoot);
        File.WriteAllBytes(Path.Combine(_rigRoot, "krishna.rigged.blend"), new byte[] { 0x42, 0x4C, 0x45, 0x4E, 0x44 });
    }

    public void Dispose()
    {
        try { if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true); } catch { }
    }

    [Fact]
    public async Task Dispatch_HappyPath_PostsLipSync3D_AndCopiesMp4_AndReportsQcOk()
    {
        var voice = WriteVoice("krishna.wav");
        var stub  = new GatewayStub { ReportedDriftMs = 22.0 };
        var sut   = NewDispatcher(stub);
        var output = Path.Combine(_root, "shots", "b01.mp4");

        var result = await sut.DispatchAsync(NewRequest("b01", "krishna", voice, output), CancellationToken.None);

        stub.Calls.Should().ContainSingle().Which.Should().Be("POST /api/lipsync/3d");
        File.Exists(output).Should().BeTrue();
        File.ReadAllBytes(output).Should().Equal(GatewayStub.RenderPayload);
        result.OutputPath.Should().Be(output);
        result.DriftMs.Should().Be(22.0);
        result.Qc.Should().Be("ok");

        // Body shape
        stub.LastBody.Should().NotBeNull();
        using var doc = JsonDocument.Parse(stub.LastBody!);
        doc.RootElement.GetProperty("characterId").GetString().Should().Be("krishna");
        doc.RootElement.GetProperty("audioPath").GetString().Should().Be(voice);
        doc.RootElement.GetProperty("rigBlendPath").GetString().Should().EndWith("krishna.rigged.blend");
        doc.RootElement.GetProperty("render").GetBoolean().Should().BeTrue();
        doc.RootElement.GetProperty("riggingServiceUrl").GetString().Should().Be("http://riggingservice:8080");
    }

    [Fact]
    public async Task Dispatch_QcWarning_WhenDriftBetweenSoftAndHardThresholds()
    {
        var voice = WriteVoice("krishna.wav");
        var stub  = new GatewayStub { ReportedDriftMs = 78.5 }; // > 60 ms soft, < 100 ms hard.
        var sut   = NewDispatcher(stub);
        var output = Path.Combine(_root, "shots", "b02.mp4");

        var result = await sut.DispatchAsync(NewRequest("b02", "krishna", voice, output), CancellationToken.None);
        result.DriftMs.Should().Be(78.5);
        result.Qc.Should().Be("warning");
    }

    [Fact]
    public async Task Dispatch_Throws_WhenServerDriftGate422()
    {
        // Server-side hard gate (drift > 100 ms) returns HTTP 422 — surface, never silently fall back.
        var voice = WriteVoice("krishna.wav");
        var stub  = new GatewayStub { OverrideStatus = HttpStatusCode.UnprocessableEntity, OverrideBody = "{\"error\":\"drift gate failed: 142.7 ms\"}" };
        var sut   = NewDispatcher(stub);
        var act = () => sut.DispatchAsync(NewRequest("b03", "krishna", voice, Path.Combine(_root, "x.mp4")), CancellationToken.None);
        var ex = await act.Should().ThrowAsync<InvalidOperationException>();
        ex.Which.Message.Should().Contain("LipSync3D failed").And.Contain("422").And.Contain("drift gate");
    }

    [Fact]
    public async Task Dispatch_Throws_WhenBackendDown500()
    {
        var voice = WriteVoice("krishna.wav");
        var stub  = new GatewayStub { OverrideStatus = HttpStatusCode.InternalServerError, OverrideBody = "engine off" };
        var sut   = NewDispatcher(stub);
        var act = () => sut.DispatchAsync(NewRequest("b04", "krishna", voice, Path.Combine(_root, "x.mp4")), CancellationToken.None);
        var ex = await act.Should().ThrowAsync<InvalidOperationException>();
        ex.Which.Message.Should().Contain("500").And.Contain("engine off");
    }

    [Fact]
    public async Task Dispatch_Throws_WhenRiggedBlendMissing()
    {
        var voice = WriteVoice("krishna.wav");
        var sut = NewDispatcher(new GatewayStub());
        var act = () => sut.DispatchAsync(NewRequest("b05", "missing_char", voice, Path.Combine(_root, "x.mp4")), CancellationToken.None);
        var ex = await act.Should().ThrowAsync<FileNotFoundException>();
        ex.Which.Message.Should().Contain("missing_char").And.Contain("KAN-30");
    }

    [Fact]
    public async Task Dispatch_Throws_WhenVoiceMissing()
    {
        var sut = NewDispatcher(new GatewayStub());
        var act = () => sut.DispatchAsync(new TalkingCharacter3DShotRequest(
            BeatId: "b06", CharacterId: "krishna", VoicePath: null!,
            DurationSec: 3, Camera: CameraMove.Static, Lens: Lens.Portrait50mm, Lighting: "rim",
            OutputPath: Path.Combine(_root, "x.mp4"), IntermediateDir: _root,
            Engine: ShotEngine.TalkingCharacter3D), CancellationToken.None);
        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task Dispatch_Throws_WhenVoiceFileNotOnDisk()
    {
        var sut = NewDispatcher(new GatewayStub());
        var act = () => sut.DispatchAsync(new TalkingCharacter3DShotRequest(
            BeatId: "b07", CharacterId: "krishna", VoicePath: Path.Combine(_root, "absent.wav"),
            DurationSec: 3, Camera: CameraMove.Static, Lens: Lens.Portrait50mm, Lighting: "rim",
            OutputPath: Path.Combine(_root, "x.mp4"), IntermediateDir: _root,
            Engine: ShotEngine.TalkingCharacter3D), CancellationToken.None);
        await act.Should().ThrowAsync<FileNotFoundException>();
    }

    [Fact]
    public async Task Dispatch_Throws_WhenCharacterIdEmpty()
    {
        var voice = WriteVoice("krishna.wav");
        var sut = NewDispatcher(new GatewayStub());
        var act = () => sut.DispatchAsync(new TalkingCharacter3DShotRequest(
            BeatId: "b08", CharacterId: "", VoicePath: voice,
            DurationSec: 3, Camera: CameraMove.Static, Lens: Lens.Portrait50mm, Lighting: "rim",
            OutputPath: Path.Combine(_root, "x.mp4"), IntermediateDir: _root,
            Engine: ShotEngine.TalkingCharacter3D), CancellationToken.None);
        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task Dispatch_Throws_OnUnsupportedEngine()
    {
        var voice = WriteVoice("krishna.wav");
        var sut = NewDispatcher(new GatewayStub());
        var act = () => sut.DispatchAsync(new TalkingCharacter3DShotRequest(
            BeatId: "b09", CharacterId: "krishna", VoicePath: voice,
            DurationSec: 3, Camera: CameraMove.Static, Lens: Lens.Portrait50mm, Lighting: "rim",
            OutputPath: Path.Combine(_root, "x.mp4"), IntermediateDir: _root,
            Engine: ShotEngine.Cinematic3D), CancellationToken.None);
        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task Dispatch_Throws_WhenLipSync3DReportsMissingMp4()
    {
        var voice = WriteVoice("krishna.wav");
        var stub  = new GatewayStub { OmitMp4Path = true };
        var sut   = NewDispatcher(stub);
        var act = () => sut.DispatchAsync(NewRequest("b10", "krishna", voice, Path.Combine(_root, "x.mp4")), CancellationToken.None);
        var ex = await act.Should().ThrowAsync<InvalidOperationException>();
        ex.Which.Message.Should().Contain("did not return an Mp4Path");
    }

    // ── fixtures ─────────────────────────────────────────────────────────

    private FirstMovieTalkingCharacter3DDispatcher NewDispatcher(GatewayStub stub)
    {
        var http = new HttpClient(stub) { BaseAddress = new Uri("http://gateway.test/") };
        var opts = Options.Create(new FirstMovieOptions
        {
            OutputRoot         = _root,
            GatewayBaseUrl     = "http://gateway.test/",
            RiggingAssetsRoot  = _rigRoot,
            RiggingServiceUrl  = "http://riggingservice:8080",
            LipSyncDriftWarnMs = 60.0
        });
        return new FirstMovieTalkingCharacter3DDispatcher(http, opts, NullLogger<FirstMovieTalkingCharacter3DDispatcher>.Instance);
    }

    private TalkingCharacter3DShotRequest NewRequest(string beatId, string character, string voice, string output) => new(
        BeatId: beatId, CharacterId: character, VoicePath: voice,
        DurationSec: 3.0, Camera: CameraMove.Static, Lens: Lens.Portrait50mm, Lighting: "rim",
        OutputPath: output, IntermediateDir: Path.Combine(_root, "talkingchar3d"),
        Engine: ShotEngine.TalkingCharacter3D);

    private string WriteVoice(string name)
    {
        var p = Path.Combine(_root, name);
        File.WriteAllBytes(p, Encoding.ASCII.GetBytes("RIFFstubWAV"));
        return p;
    }

    private sealed class GatewayStub : HttpMessageHandler
    {
        public HttpStatusCode? OverrideStatus { get; set; }
        public string? OverrideBody { get; set; }
        public double? ReportedDriftMs { get; set; } = 18.0;
        public bool OmitMp4Path { get; set; } = false;
        public List<string> Calls { get; } = new();
        public string? LastBody { get; private set; }

        public static readonly byte[] RenderPayload = Encoding.ASCII.GetBytes("LIPSYNC3D-MP4");

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var path = request.RequestUri!.AbsolutePath;
            Calls.Add($"{request.Method} {path}");
            LastBody = request.Content is null ? null : await request.Content.ReadAsStringAsync(ct);

            if (OverrideStatus is HttpStatusCode s)
                return new HttpResponseMessage(s) { Content = new StringContent(OverrideBody ?? string.Empty) };

            if (request.Method == HttpMethod.Post && path == "/api/lipsync/3d")
            {
                string? mp4 = null;
                if (!OmitMp4Path)
                {
                    mp4 = Path.Combine(Path.GetTempPath(), $"lipsync3d_{Guid.NewGuid():N}.mp4");
                    File.WriteAllBytes(mp4, RenderPayload);
                }
                return JsonOk(new
                {
                    characterId       = "krishna",
                    animatedBlendPath = "/tmp/krishna.animated.blend",
                    mp4Path           = mp4,
                    visemesCount      = 12,
                    driftMs           = ReportedDriftMs,
                    durationSec       = 3.0
                });
            }
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        }

        private static HttpResponseMessage JsonOk(object body) =>
            new(HttpStatusCode.OK) { Content = JsonContent.Create(body) };
    }
}
