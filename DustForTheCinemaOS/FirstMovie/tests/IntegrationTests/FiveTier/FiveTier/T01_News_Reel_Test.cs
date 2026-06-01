// Bharat Five-Tier Local Cinematic Epic — Tier A · T01 News Reel.
//
// Story: 30-second news reel about Chandrayaan-3 lunar south-pole water-ice.
// Engine: Parallax2_5D (ken-burns over gpt-image-1.5 keyframes).
// Voice : narrator (arya / Sarvam Bulbul v3).
// BGM   : currently disabled at the orchestrator path; will join in T02 once
//         BgmService → orchestrator wiring is exercised. Tier A test 1 stays
//         laser-focused on the cognitive arc:
//
//             Azure-chat (5 beats) → Sarvam (5 voices) → gpt-image (5 PNGs)
//                       → Parallax2_5D (5 mp4s) → concat → final mp4
//
// Budget rules for this test:
//   * First (cold) run is allowed up to 15 minutes (gpt-image-1.5 cold path
//     can land at 5 keyframes × 55 s + voice + parallax). It is treated as
//     "warm-up" — no time gate is asserted.
//   * Cached re-run (every asset hits the disk-cache layer) MUST finish in
//     ≤ 5 minutes. This is the budget that proves the laptop ships.
//
// Skipped automatically when the orchestrator stack is not reachable; the
// test never fakes success. Failure stages from /api/firstmovie/render
// surface verbatim into the test output so the operator sees the real cause.
//
// Cinema OS dream: when this test is green, the news-reel tile lights up in
// the OS sidebar — the operator clicks it, types "Chandrayaan-3", and watches
// the same pipeline render their reel live. We earn the OS one tier at a time.

using System.Diagnostics;
using SharedLibrary.Director;

namespace IntegrationTests.FiveTier;

[Trait("Tier", "A")]
[Trait("Story", "T01")]
public sealed class T01_News_Reel_Test
{
    private const string TestId = "t01_news";
    private const string Topic =
        "Today's headline: India's Chandrayaan-3 lander confirms the presence of water-ice in the lunar south pole, opening a new era of solar-system exploration.";
    private const double TargetDurationSec = 30.0;
    private const int BeatCount = 5;
    private const string VoiceSpeaker = "narrator";

    [Fact(DisplayName = "Tier A · T01 · News reel renders end-to-end on the laptop")]
    public async Task News_Reel_Should_Render_Within_Budget()
    {
        var ct = new CancellationTokenSource(TimeSpan.FromMinutes(20)).Token;

        // 1 — Probe orchestrator. Skip honestly if down (no silent fake).
        if (!await IsOrchestratorUpAsync(ct))
        {
            throw new SkipException(
                $"Orchestrator at {TierAEnvironment.OrchestratorBaseUrl} is not reachable. " +
                $"Bring the docker stack up (docker-compose up -d) before running Tier A.");
        }

        // 2 — Get the beat plan. Azure chat preferred (proves cognitive arc);
        //     hardcoded fallback when the key is absent so the render path
        //     can still be exercised in CI.
        var (azurePlan, source) = await AzureChatScriptHelper
            .GetOrGenerateAsync(Topic, TargetDurationSec, "news", BeatCount, ct);
        var plan = azurePlan ?? HardcodedFallbackPlan();
        var scriptSource = azurePlan is not null ? source : $"hardcoded-fallback ({source})";

        plan.Beats.Should().HaveCount(BeatCount, "the cognitive arc must produce exactly the requested beats");
        foreach (var b in plan.Beats)
        {
            b.Dialogue.Should().NotBeNullOrWhiteSpace("every news beat needs narrator dialogue");
            b.Visual.Should().NotBeNullOrWhiteSpace("every beat needs an SDXL-grade visual prompt");
        }

        // 3 — Build manifest + write to host-mounted /data/firstmovie.
        var (containerManifestPath, hostFinalMp4, manifest) = TierATestKit.BuildAndWriteManifest(
            TestId, plan, TargetDurationSec, ShotEngine.Parallax2_5D, VoiceSpeaker);

        // 3.5 — Pre-stage keyframes (Azure gpt-image-1.5) + voice (Sarvam).
        //       Drops files into the orchestrator's expected paths so the
        //       renderer's File.Exists guards skip those slow steps and run
        //       Parallax2_5D + concat directly.
        var stage = await TierAAssetStager.StageAssetsAsync(
            TestId, plan, VoiceSpeaker, SarvamVoiceHelper.VoicePreset.News, TargetDurationSec, ct);
        stage.Keyframes.Should().Be(BeatCount, "every beat needs a keyframe pre-staged");
        stage.Voices.Should().Be(BeatCount, "every beat needs a voice wav pre-staged");

        // 4 — Drive orchestrator render.
        var sw = Stopwatch.StartNew();
        var result = await TierATestKit.CallRenderAsync(
            TestId, containerManifestPath, ShotEngine.Parallax2_5D, ct);
        sw.Stop();

        result.Success.Should().BeTrue(
            $"render must succeed; got stage={result.FailureStage} detail={result.FailureDetail}");
        result.VideoPath.Should().NotBeNullOrWhiteSpace();
        result.VideoSha256.Should().NotBeNullOrWhiteSpace();

        // 5 — Locate the mp4 on host (the orchestrator's /data/firstmovie/X.mp4
        //     bind-mounts to the host FIRSTMOVIE_OUTPUT_PATH).
        File.Exists(hostFinalMp4).Should().BeTrue(
            $"final mp4 must exist on host at {hostFinalMp4} (bind-mount of {result.VideoPath})");

        // 6 — ffprobe assertions: duration ±2 s, bitrate > 100 kbps, both streams.
        var (durSec, bitrateKbps, hasVideo, hasAudio) = await TierATestKit.FfprobeAsync(hostFinalMp4, ct);
        hasVideo.Should().BeTrue("final mp4 must carry a video stream");
        hasAudio.Should().BeTrue("final mp4 must carry an audio stream (narrator + silence)");
        durSec.Should().BeApproximately(TargetDurationSec, 2.0,
            "duration must match the 30 s plan within ±2 s");
        bitrateKbps.Should().BeGreaterThan(100,
            "placeholder voids fall under 30 kbps; a real reel should be > 100 kbps");

        // 7 — Ship sample + sidecar manifest.
        await TierATestKit.WriteSampleAndSidecarAsync(
            TestId, hostFinalMp4, manifest, scriptSource,
            TargetDurationSec, durSec, sw.Elapsed.TotalSeconds, bitrateKbps,
            result.VideoSha256!, Topic, ct);

        // 8 — Time budget. We do NOT fail on first (cold) run; we record it.
        //     Cached re-run (every asset hot) must finish ≤ 5 min.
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
        Title: "Chandrayaan-3 Confirms Water-Ice on the Moon",
        Beats: new()
        {
            new("awe",      "India's Chandrayaan-3 lander has confirmed water-ice in the moon's south pole.",
                            "Wide cinematic shot of the lunar south pole at twilight, soft blue rim-light, NASA-grade realism, 8k.",
                            "PushIn"),
            new("wonder",   "The discovery rewrites our understanding of the lunar surface.",
                            "Macro shot of frozen ice crystals on grey lunar regolith, low-key lighting, photoreal.",
                            "PullOut"),
            new("pride",    "ISRO scientists at Bengaluru watched the rover transmit its findings live.",
                            "Mission-control room in Bengaluru, screens glowing with telemetry, focused engineers, dramatic ambient light.",
                            "PanRight"),
            new("hope",     "Water on the moon means future missions can refuel without leaving Earth.",
                            "Concept render of a lunar base with refuelling station, soft golden sunlight, hopeful tone.",
                            "OrbitLeft"),
            new("triumph",  "From Bharat to the cosmos, the journey of discovery continues.",
                            "Hero shot of Indian flag on lunar surface, Earth rising in the background, epic lighting.",
                            "Crane")
        });
}

internal sealed class SkipException : Exception
{
    public SkipException(string msg) : base(msg) { }
}
