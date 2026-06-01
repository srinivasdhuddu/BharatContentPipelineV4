// Bharat Five-Tier Local Cinematic Epic — Tier A · T02 Devotional Reel.
//
// Story: 30-second devotional reel — a bhakti vignette about Lord Krishna's
// flute beside the Yamuna at dawn. Same Parallax2_5D engine, same five-beat
// arc, but a fundamentally different cognitive mood: slow, ritual, reverent.
// Voice flips to "krishna" (Sarvam abhilash) so the narrator-arc and the
// devotional-arc both burn through the speaker registry — that's how Tier A
// proves the Cinema OS cognitive router can swap *voice* and *aesthetic*
// without touching the rendering rails.
//
// Cinema OS dream: the devotional tile lights up alongside the news tile —
// one click takes the operator from breaking-news to bhajan, same laptop,
// same 5-min budget, same router. That's the OS earning its name.

using System.Diagnostics;
using SharedLibrary.Director;

namespace IntegrationTests.FiveTier;

[Trait("Tier", "A")]
[Trait("Story", "T02")]
public sealed class T02_Devotional_Reel_Test
{
    private const string TestId = "t02_devotional";
    private const string Topic =
        "A devotional vignette: Lord Krishna playing his flute beside the Yamuna at dawn — the gopis pause, the river slows, and the universe leans in to listen.";
    private const double TargetDurationSec = 30.0;
    private const int BeatCount = 5;
    private const string VoiceSpeaker = "krishna";

    [Fact(DisplayName = "Tier A · T02 · Devotional reel renders end-to-end on the laptop")]
    public async Task Devotional_Reel_Should_Render_Within_Budget()
    {
        var ct = new CancellationTokenSource(TimeSpan.FromMinutes(20)).Token;

        if (!await IsOrchestratorUpAsync(ct))
        {
            throw new SkipException(
                $"Orchestrator at {TierAEnvironment.OrchestratorBaseUrl} is not reachable. " +
                $"Bring the docker stack up (docker-compose up -d) before running Tier A.");
        }

        var (azurePlan, source) = await AzureChatScriptHelper
            .GetOrGenerateAsync(Topic, TargetDurationSec, "devotional", BeatCount, ct);
        var plan = azurePlan ?? HardcodedFallbackPlan();
        var scriptSource = azurePlan is not null ? source : $"hardcoded-fallback ({source})";

        // Tier A character lock: gpt-image-1.5 is stateless across calls so
        // beat-to-beat character identity drifts (different Krishna face, gopis
        // morphing, etc.). For a 30-second devotional reel that's jarring.
        // Pin every beat to the SAME visual prompt — Sarvam still narrates the
        // five distinct dialogues, the camera move per beat still varies
        // (push-in / pan / orbit / crane / pull-out), so the reel breathes
        // visually without losing identity.
        var lockedVisual = plan.Beats[0].Visual;
        for (int i = 1; i < plan.Beats.Count; i++)
        {
            plan.Beats[i] = plan.Beats[i] with { Visual = lockedVisual };
        }

        plan.Beats.Should().HaveCount(BeatCount);
        foreach (var b in plan.Beats)
        {
            b.Dialogue.Should().NotBeNullOrWhiteSpace();
            b.Visual.Should().NotBeNullOrWhiteSpace();
        }

        var (containerManifestPath, hostFinalMp4, manifest) = TierATestKit.BuildAndWriteManifest(
            TestId, plan, TargetDurationSec, ShotEngine.Parallax2_5D, VoiceSpeaker);

        var stage = await TierAAssetStager.StageAssetsAsync(
            TestId, plan, VoiceSpeaker, SarvamVoiceHelper.VoicePreset.Devotional, TargetDurationSec, ct);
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
        Title: "Krishna's Flute by the Yamuna",
        Beats: new()
        {
            new("reverence", "At the first light of dawn, Krishna lifts his flute beside the still Yamuna.",
                              "Wide painterly shot of Lord Krishna in deep blue skin, peacock-feather crown, lifting a golden flute by the calm Yamuna river at sunrise, soft saffron sky, Ravi-Varma palette, hyperreal, 8k.",
                              "PushIn"),
            new("longing",    "A single note rises — and the river itself begins to listen.",
                              "Close-up of Krishna's lips on the flute, lotus petals drifting on the water, golden hour reflection, painterly bokeh, devotional warmth.",
                              "PanRight"),
            new("devotion",   "The gopis pause mid-step; their water pots forgotten, their breath held.",
                              "Three gopis in saris standing knee-deep in the river, water pots on their heads, eyes closed in bhakti-tears, soft warm light, Ravi-Varma painting style.",
                              "OrbitLeft"),
            new("union",      "The sound becomes a thread, weaving every soul into one.",
                              "Aerial dolly over Vrindavan at dawn, peacocks fan their tails, calves listen still, golden sunlight pours through banyan leaves, mythic painterly tone.",
                              "Crane"),
            new("blessing",   "And in that note, Bharat remembers — the divine never left.",
                              "Hero portrait shot of Krishna playing the flute, peacock feathers haloing his head, soft golden divine glow, blue-violet sunrise sky, Pattachitra accents.",
                              "PullOut")
        });
}
