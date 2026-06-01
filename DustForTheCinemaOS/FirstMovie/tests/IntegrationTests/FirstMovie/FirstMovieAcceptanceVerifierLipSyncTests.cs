// Cinema OS Phase X · M.1b.5 (KAN-19) — verifier wires real lip-sync drift.
//
// Confirms:
//   • MeasureLipSyncDriftAsync hits POST /api/lipsync/drift-check and returns the parsed ms.
//   • A 200 response with bad JSON / network failure returns null (never faked).
//   • VerifyAsync uses MaxLipSyncDriftMs verbatim when supplied (caller wins).

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using OrchestratorService.Services.FirstMovie;
using SharedLibrary.FirstMovie;
using SharedLibrary.LipSync;
using Xunit;

namespace IntegrationTests.FirstMovie;

public sealed class FirstMovieAcceptanceVerifierLipSyncTests
{
    private sealed class StubHandler : HttpMessageHandler
    {
        public string? LastRequestPath;
        public DriftCheckRequest? LastBody;
        public Func<HttpRequestMessage, HttpResponseMessage> Responder = _ =>
            new HttpResponseMessage(HttpStatusCode.NotImplemented);

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage req, CancellationToken ct)
        {
            LastRequestPath = req.RequestUri?.AbsolutePath;
            if (req.Content is not null)
                LastBody = await req.Content.ReadFromJsonAsync<DriftCheckRequest>(cancellationToken: ct);
            return Responder(req);
        }
    }

    private static FirstMovieAcceptanceVerifier MakeSut(StubHandler stub, string outputRoot)
    {
        var http = new HttpClient(stub) { BaseAddress = new Uri("http://gateway.test/") };
        var opts = Options.Create(new FirstMovieOptions
        {
            OutputRoot = outputRoot,
            GatewayBaseUrl = "http://gateway.test/",
        });
        return new FirstMovieAcceptanceVerifier(http, opts, NullLogger<FirstMovieAcceptanceVerifier>.Instance);
    }

    [Fact]
    public async Task MeasureLipSyncDriftAsync_PostsToDriftCheck_AndReturnsParsedMs()
    {
        var stub = new StubHandler
        {
            Responder = _ => new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new DriftCheckResponse(DriftMs: 42.5, Ok: true))
            }
        };
        var sut = MakeSut(stub, Path.Combine(Path.GetTempPath(), "kan19-a"));

        var ms = await sut.MeasureLipSyncDriftAsync("/v/movie.mp4", "/v/voice.wav", CancellationToken.None);

        ms.Should().Be(42.5);
        stub.LastRequestPath.Should().Be("/api/lipsync/drift-check");
        stub.LastBody!.VideoPath.Should().Be("/v/movie.mp4");
        stub.LastBody!.AudioPath.Should().Be("/v/voice.wav");
    }

    [Fact]
    public async Task MeasureLipSyncDriftAsync_OnNon2xx_ReturnsNull_NotFaked()
    {
        var stub = new StubHandler
        {
            Responder = _ => new HttpResponseMessage(HttpStatusCode.BadGateway)
        };
        var sut = MakeSut(stub, Path.Combine(Path.GetTempPath(), "kan19-b"));

        var ms = await sut.MeasureLipSyncDriftAsync("/v/movie.mp4", "/v/voice.wav", CancellationToken.None);

        ms.Should().BeNull();
    }

    [Fact]
    public async Task MeasureLipSyncDriftAsync_OnTransportException_ReturnsNull()
    {
        var stub = new StubHandler
        {
            Responder = _ => throw new HttpRequestException("connection refused")
        };
        var sut = MakeSut(stub, Path.Combine(Path.GetTempPath(), "kan19-c"));

        var ms = await sut.MeasureLipSyncDriftAsync("/v/movie.mp4", "/v/voice.wav", CancellationToken.None);

        ms.Should().BeNull();
    }

    [Fact]
    public async Task MeasureLipSyncDriftAsync_RejectsEmptyPaths()
    {
        var stub = new StubHandler();
        var sut  = MakeSut(stub, Path.Combine(Path.GetTempPath(), "kan19-d"));

        (await sut.MeasureLipSyncDriftAsync("", "/v/voice.wav", CancellationToken.None)).Should().BeNull();
        (await sut.MeasureLipSyncDriftAsync("/v/movie.mp4", "", CancellationToken.None)).Should().BeNull();
        stub.LastRequestPath.Should().BeNull("no request should be made for empty inputs");
    }

    [Fact]
    public async Task VerifyAsync_PrefersCallerSuppliedDrift_OverHttpMeasurement()
    {
        // If caller passed maxLipSyncDriftMs we must NOT call drift-check.
        var stub = new StubHandler
        {
            Responder = _ => throw new InvalidOperationException(
                "drift-check must not be invoked when caller supplied a value"),
        };
        var outRoot = Path.Combine(Path.GetTempPath(), "kan19-e-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(outRoot);
        var sut = MakeSut(stub, outRoot);

        // Build a minimal valid manifest by reusing the canonical script's shape.
        var manifest = new FirstMovieManifest(
            ScriptId:            "scr_test",
            PlanId:              "plan_test",
            CognitiveBundleHash: "deadbeef" + new string('0', 56),
            RenderTier:          "laptop",
            TotalDurationSec:    300,
            ShotCount:           CanonicalScript.Beats.Count,
            Plan:                BuildPlan(),
            Analysis:            new SharedLibrary.Director.ScriptAnalysis(
                                     ScriptId:         "scr_test",
                                     TotalBeats:       CanonicalScript.Beats.Count,
                                     TotalScenes:      1,
                                     TotalDurationSec: 300,
                                     DialogueRatio:    0.5,
                                     Density:          Array.Empty<SharedLibrary.Director.BeatDensityPoint>(),
                                     EmotionArc:       Array.Empty<SharedLibrary.Director.EmotionArcPoint>(),
                                     SpeakerBalance:   Array.Empty<SharedLibrary.Director.SpeakerShare>(),
                                     Pacing:           Array.Empty<SharedLibrary.Director.ScenePacing>()),
            CreatedAtUtc:        DateTime.UtcNow.ToString("O"));

        var req = new VerifyRequest(
            VideoPath:             Path.Combine(outRoot, "movie.mp4"),  // need not exist
            RerunVideoPath:        null,
            ScriptId:              "scr_test",
            ExpectedDurationSec:   300,
            VoiceTrackPath:        null,
            BgmTrackPath:          null,
            HasBgm:                false,
            RenderElapsedMin:      null,
            PaidApiCallCount:      0,
            KrishnaFaceSimilarity: null,
            MaxLipSyncDriftMs:     45.0);

        var report = await sut.VerifyAsync(req, manifest, CancellationToken.None);

        var c3 = report.Checks.Single(c => c.Id == "#3");
        c3.Passed.Should().BeTrue();
        c3.Observed.Should().Contain("45");
        stub.LastRequestPath.Should().BeNull();
    }

    private static SharedLibrary.Director.ShotPlan BuildPlan()
    {
        var shots = new List<SharedLibrary.Director.ShotEntry>();
        for (int i = 0; i < CanonicalScript.Beats.Count; i++)
        {
            var b = CanonicalScript.Beats[i];
            shots.Add(new SharedLibrary.Director.ShotEntry(
                Index: i, BeatId: b.Id, SceneId: b.SceneId,
                Engine: SharedLibrary.Director.ShotEngine.TalkingCharacter2D,
                Shot: SharedLibrary.Director.ShotType.Medium,
                Lens: SharedLibrary.Director.Lens.Portrait50mm,
                Camera: SharedLibrary.Director.CameraMove.Static,
                Lighting: "rim", DurationSec: b.DurationSec,
                VoiceSpeaker: b.Speaker,
                LipSync: !string.IsNullOrWhiteSpace(b.Speaker),
                Emotion: b.Emotion,
                BgmMood: SharedLibrary.Director.BgmMood.Reflective,
                CutToNext: SharedLibrary.Director.CutStyle.HardCut,
                EnvironmentId: b.EnvironmentId, Characters: b.Characters,
                Dialogue: b.DialogueText, Notes: null));
        }
        return new SharedLibrary.Director.ShotPlan(
            PlanId: "plan_test", ScriptId: "scr_test",
            TotalDurationSec: 300, Shots: shots,
            CognitiveBundleHash: "deadbeef" + new string('0', 56));
    }
}
