// Bharat Five-Tier Local Cinematic Epic — Tier A · T03 Motivational Reel.
//
// Story: 30-second motivational reel — a five-beat arc on the warrior-spirit
// of Arjuna at Kurukshetra, framed for a young Bharat dreaming big in 2026.
// Voice: "arjuna" (Sarvam hitesh) — the third Sarvam speaker registers, the
// Tier A speaker matrix is now {narrator, krishna, arjuna} — full coverage.
//
// Engine stays Parallax2_5D. The story shape (rise → struggle → guidance →
// resolve → call-to-action) is intentionally distinct from T01 (news arc)
// and T02 (devotional arc) so the cognitive router proves it can hold three
// different rhetorical shapes inside the same render rails.
//
// Cinema OS dream: when the operator wants to motivate someone, they pick
// "motivational" in the OS — same laptop, same router, ten different topics
// in a single afternoon, $0 marginal cost after the first cache hit.

using System.Diagnostics;
using SharedLibrary.Director;

namespace IntegrationTests.FiveTier;

[Trait("Tier", "A")]
[Trait("Story", "T03")]
public sealed class T03_Motivational_Reel_Test
{
    private const string TestId = "t03_motivational";
    private const string Topic =
        "A motivational vignette: when Arjuna's bow trembled at Kurukshetra, Krishna reminded him that doubt is the gateway to dharma — every young Bharat who hesitates today walks the same path.";
    private const double TargetDurationSec = 30.0;
    private const int BeatCount = 5;
    private const string VoiceSpeaker = "arjuna";

    [Fact(DisplayName = "Tier A · T03 · Motivational reel renders end-to-end on the laptop")]
    public async Task Motivational_Reel_Should_Render_Within_Budget()
    {
        var ct = new CancellationTokenSource(TimeSpan.FromMinutes(20)).Token;

        if (!await IsOrchestratorUpAsync(ct))
        {
            throw new SkipException(
                $"Orchestrator at {TierAEnvironment.OrchestratorBaseUrl} is not reachable. " +
                $"Bring the docker stack up (docker-compose up -d) before running Tier A.");
        }

        var (azurePlan, source) = await AzureChatScriptHelper
            .GetOrGenerateAsync(Topic, TargetDurationSec, "motivational", BeatCount, ct);
        var plan = azurePlan ?? HardcodedFallbackPlan();
        var scriptSource = azurePlan is not null ? source : $"hardcoded-fallback ({source})";

        plan.Beats.Should().HaveCount(BeatCount);
        foreach (var b in plan.Beats)
        {
            b.Dialogue.Should().NotBeNullOrWhiteSpace();
            b.Visual.Should().NotBeNullOrWhiteSpace();
        }

        var (containerManifestPath, hostFinalMp4, manifest) = TierATestKit.BuildAndWriteManifest(
            TestId, plan, TargetDurationSec, ShotEngine.Parallax2_5D, VoiceSpeaker);

        var stage = await TierAAssetStager.StageAssetsAsync(
            TestId, plan, VoiceSpeaker, SarvamVoiceHelper.VoicePreset.Motivational, TargetDurationSec, ct);
        stage.Keyframes.Should().Be(BeatCount);
        stage.Voices.Should().Be(BeatCount);

        var sw = Stopwatch.StartNew();
        var result = await TierATestKit.CallRenderAsync(
            TestId, containerManifestPath, ShotEngine.Parallax2_5D, ct);
        sw.Stop();

        result.Success.Should().BeTrue(
            $"render must succeed; got stage={result.FailureStage} detail={result.FailureDetail}");
        result.VideoPath.Should().NotBeNullOrWhiteSpace();
        result.VideoSha256.Should().NotBeNullOrWhiteSpace();

        File.Exists(hostFinalMp4).Should().BeTrue(
            $"final mp4 must exist on host at {hostFinalMp4}");

        var (durSec, bitrateKbps, hasVideo, hasAudio) = await TierATestKit.FfprobeAsync(hostFinalMp4, ct);
        hasVideo.Should().BeTrue();
        hasAudio.Should().BeTrue();
        durSec.Should().BeApproximately(TargetDurationSec, 2.0);
        bitrateKbps.Should().BeGreaterThan(100);

        await TierATestKit.WriteSampleAndSidecarAsync(
            TestId, hostFinalMp4, manifest, scriptSource,
            TargetDurationSec, durSec, sw.Elapsed.TotalSeconds, bitrateKbps,
            result.VideoSha256!, Topic, ct);

        var sentinel = Path.Combine(TierAEnvironment.SamplesDir, $"{TestId}.first-run.flag");
        if (!File.Exists(sentinel))
        {
            await File.WriteAllTextAsync(sentinel,
                $"first-run wallTimeSec={sw.Elapsed.TotalSeconds:F1} at {DateTime.UtcNow:O}", ct);
        }
        else
        {
            sw.Elapsed.TotalMinutes.Should().BeLessThan(5.0,
                $"cached re-run must honour the 5-min Tier A budget (was {sw.Elapsed.TotalMinutes:F2} min)");
        }
    }

    private static async Task<bool> IsOrchestratorUpAsync(CancellationToken ct)
    {
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
            using var resp = await http.GetAsync(
                $"{TierAEnvironment.OrchestratorBaseUrl}/api/firstmovie/health", ct);
            return resp.IsSuccessStatusCode;
        }
        catch { return false; }
    }

    private static TierABeatPlan HardcodedFallbackPlan() => new(
        Title: "Arjuna's Doubt — A Call to Dharma",
        Beats: new()
        {
            new("doubt",     "On the eve of battle, even the greatest archer trembled.",
                              "Wide cinematic shot of Arjuna in golden armour kneeling on his chariot at Kurukshetra dusk, bow lowered, golden-orange dust haze, dramatic backlight, Ravi-Varma painterly realism, 8k.",
                              "PushIn"),
            new("burden",    "His arms slackened, his Gandiva slipped — the weight of the world had found him.",
                              "Close-up of Arjuna's hands releasing the legendary bow Gandiva, sweat on his brow, eyes wet with conflict, painterly side-light, photoreal-painting hybrid.",
                              "PanLeft"),
            new("guidance",  "Then a calm voice reminded him — even doubt is the doorway to dharma.",
                              "Two-shot: Krishna in serene blue glow at the chariot reins beside Arjuna, soft golden divine light around Krishna, painterly Mahabharata aesthetic.",
                              "OrbitRight"),
            new("resolve",   "He lifted his bow again — not for victory, but for righteousness.",
                              "Hero shot of Arjuna standing tall, Gandiva drawn, golden sunset arrows of light streaming around him, dust particles aglow, epic mythic palette.",
                              "Crane"),
            new("call",      "Today every young Bharat carries that same bow — and the same choice.",
                              "Modern split-frame: a young Indian student in a college library at sunrise, eyes intent on a textbook, golden hour rim-light — and the silhouette of Arjuna's bow superimposed faintly across the page.",
                              "PullOut")
        });
}
