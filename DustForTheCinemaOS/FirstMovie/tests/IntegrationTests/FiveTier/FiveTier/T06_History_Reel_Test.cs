// Bharat Five-Tier Local Cinematic Epic — Tier B · T06 History Reel.
//
// Story: 60-second history reel — a sweep through the 5,000-year arc of
// Bharat in 8 beats: Indus → Vedic → Maurya → Gupta → Chola → Mughal →
// British → Independence. Period-accurate aesthetic per beat (the visual
// lock from T02 stays OFF — every beat is a different era).
// Voice: "narrator" (Sarvam Anushka) with the new History preset
// (pace 0.88, pitch −0.08) — slowest of the lot, dropped pitch for gravitas.
//
// What we exercise here:
//   * The 60s + 8-beat long-form gate (same as T04).
//   * Period-piece visual range — gpt-image-1.5 is asked to swing from
//     bronze-age seals to satellite-era Delhi inside a single reel.
//   * Documentary cadence — long inter-sentence pauses (InjectPauses + slow
//     pace) prove the voice helper's prosody knobs scale to gravitas.
//
// Cinema OS dream: a single tile labelled "History" — the operator types
// "the story of Indian textiles", "the story of Tamil cinema", "the story
// of the rupee" — and the same engine sweeps the same 60 seconds across a
// new period palette every time.

using System.Diagnostics;
using SharedLibrary.Director;

namespace IntegrationTests.FiveTier;

[Trait("Tier", "B")]
[Trait("Story", "T06")]
public sealed class T06_History_Reel_Test
{
    private const string TestId = "t06_history";
    private const string Topic =
        "A 60-second history reel: the 5,000-year arc of Bharat told in 8 beats — from the streets of Mohenjo-daro through Vedic dawns, Maurya empire, Gupta golden age, Chola seas, Mughal courts, British struggle, to the tricolour rising over Red Fort in 1947.";
    private const double TargetDurationSec = 60.0;
    private const int BeatCount = 8;
    private const string VoiceSpeaker = "narrator";

    [Fact(DisplayName = "Tier B · T06 · History reel renders end-to-end on the laptop")]
    public async Task History_Reel_Should_Render_Within_Budget_E2E()
    {
        var ct = new CancellationTokenSource(TimeSpan.FromMinutes(20)).Token;

        if (!await IsOrchestratorUpAsync(ct))
        {
            throw new SkipException(
                $"Orchestrator at {TierAEnvironment.OrchestratorBaseUrl} is not reachable. " +
                $"Bring the docker stack up (docker-compose up -d) before running Tier B.");
        }

        var (azurePlan, source) = await AzureChatScriptHelper
            .GetOrGenerateAsync(Topic, TargetDurationSec, "history", BeatCount, ct);
        var plan = azurePlan ?? HardcodedFallbackPlan();
        var scriptSource = azurePlan is not null ? source : $"hardcoded-fallback ({source})";

        plan.Beats.Should().HaveCount(BeatCount, "the historical arc must produce exactly 8 era-beats");
        foreach (var b in plan.Beats)
        {
            b.Dialogue.Should().NotBeNullOrWhiteSpace();
            b.Visual.Should().NotBeNullOrWhiteSpace();
        }

        var (containerManifestPath, hostFinalMp4, manifest) = TierATestKit.BuildAndWriteManifest(
            TestId, plan, TargetDurationSec, ShotEngine.Parallax2_5D, VoiceSpeaker);

        var stage = await TierBAssetStager.StageAssetsAsync(
            TestId, plan, VoiceSpeaker, SarvamVoiceHelper.VoicePreset.History, TargetDurationSec, ct);
        stage.Keyframes.Should().Be(BeatCount);
        stage.Voices.Should().Be(BeatCount);

        // KAN-52 Editor Agent gate — single-speaker historical narration.
        EditorAgent.GateOrThrow(plan, _ => (VoiceSpeaker, SarvamVoiceHelper.VoicePreset.History));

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
        durSec.Should().BeApproximately(TargetDurationSec, 3.0);
        bitrateKbps.Should().BeGreaterThan(100);

        await TierBTestKit.WriteSampleAndSidecarAsync(
            TestId, hostFinalMp4, manifest, scriptSource,
            TargetDurationSec, durSec, sw.Elapsed.TotalSeconds, bitrateKbps,
            result.VideoSha256!, Topic, ct);

        var sentinel = Path.Combine(TierBEnvironment.SamplesDir, $"{TestId}.first-run.flag");
        if (!File.Exists(sentinel))
        {
            await File.WriteAllTextAsync(sentinel,
                $"first-run wallTimeSec={sw.Elapsed.TotalSeconds:F1} at {DateTime.UtcNow:O}", ct);
        }
        else
        {
            sw.Elapsed.TotalMinutes.Should().BeLessThan(7.0,
                $"cached re-run must honour the 7-min Tier B budget (was {sw.Elapsed.TotalMinutes:F2} min)");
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
        Title: "Bharat — Five Thousand Years in Sixty Seconds",
        Beats: new()
        {
            new("origin",     "Five thousand years ago, beside the Saraswati and the Sindhu, a civilisation of brick streets and bronze seals was already old.",
                              "Wide cinematic shot of Mohenjo-daro at dawn, fired-brick streets, citadel mound, women carrying pots, painterly bronze-age realism, soft golden light, 8k.",
                              "PushIn"),
            new("vedic",      "From the river-valley dawn rose the Vedic age — fire altars, hymns, and the first Sanskrit verses sung beneath a star-burnt sky.",
                              "Wide painterly shot of a Vedic fire altar in a forest grove at twilight, sages chanting around a glowing yajna, sparks rising, mythic warm tones.",
                              "PullOut"),
            new("maurya",     "Then came Chandragupta — and Ashoka — and the Maurya empire stretched from Persia to the Bay of Bengal.",
                              "Wide cinematic shot of Ashoka's stone pillar in a sunlit Mauryan court, lion capital glowing, royal procession of elephants and silk-clad ministers, painterly imperial palette.",
                              "PanRight"),
            new("gupta",      "The Gupta golden age followed — zero, the lunar calendar, classical dance, and Kalidasa's verses bloomed at once.",
                              "Wide painterly shot of a Gupta-era Nalanda-style university courtyard, scholars writing on palm leaves under banyan trees, soft saffron sunlight, classical dance silhouettes in the background.",
                              "OrbitRight"),
            new("chola",      "From the south, Chola ships rode the monsoon all the way to Sumatra — temple towers rising taller than any wave.",
                              "Wide cinematic shot of Chola wooden ships under full sail at sunrise on the Indian Ocean, coast of Bharat fading behind, gopuram silhouettes glowing, painterly seafarer realism.",
                              "Crane"),
            new("mughal",     "Centuries later, Mughal courts wove a syncretic India — Persian gardens, Bhakti songs, qawwalis at marble tombs.",
                              "Wide painterly shot of a Mughal char-bagh garden at moonrise with the Taj Mahal silhouette, qawwali musicians on a marble platform, oil-lamps glowing, deep indigo and gold palette.",
                              "PanLeft"),
            new("freedom",    "Then a long struggle — salt marches, satyagraha, sacrifice — until at last the British flag came down at midnight.",
                              "Wide cinematic shot of an anonymous procession of Indian villagers in white khadi cloth walking on a dusty road at sunset, women and men carrying small clay pots, dust haze, painterly freedom-era palette, no recognisable faces, no flags.",
                              "PushIn"),
            new("present",    "And the tricolour rose over the Red Fort — a Bharat ancient and new, written in the same long hand.",
                              "Hero shot of an old Mughal-era red sandstone fort silhouette at dawn under a saffron and indigo sky, glowing horizon, painterly modern realism, no flag, no people, mythic stillness.",
                              "PullOut")
        });
}
