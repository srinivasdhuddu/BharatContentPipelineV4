// Bharat Five-Tier Local Cinematic Epic — Tier B · T04 Storytelling Reel.
//
// Story: 60-second long-form storytelling reel — the legend of Ekalavya, the
// young tribal archer who taught himself by sculpting a clay-Drona. Eight
// beats spread across rise → discovery → devotion → mastery → ordeal → grace.
// Voice: "narrator" (Sarvam Anushka) with the new Storytelling preset
// (pace 0.92, pitch −0.02) — warm, settled, unhurried.
//
// The Tier A engine doesn't change; what we exercise here is the **duration
// knob**: 60s + 8 beats vs Tier A's 30s + 5 beats. If the Parallax2_5D path
// stays clean across a 2× longer reel, the engine passes the long-form gate.
//
// Cinema OS dream: the storytelling tile lights up — the operator types a
// myth, a fable, a personal memory, and the same router stretches the same
// rails to a full minute without adding a new line of render code.

using System.Diagnostics;
using SharedLibrary.Director;

namespace IntegrationTests.FiveTier;

[Trait("Tier", "B")]
[Trait("Story", "T04")]
public sealed class T04_Storytelling_Reel_Test
{
    private const string TestId = "t04_storytelling";
    private const string Topic =
        "Long-form storytelling: the legend of Ekalavya — the young forest-dweller who, refused by Drona, sculpted a clay statue of his guru and trained alone in the woods until he surpassed every prince of Hastinapura.";
    private const double TargetDurationSec = 60.0;
    private const int BeatCount = 8;
    private const string VoiceSpeaker = "narrator";

    [Fact(DisplayName = "Tier B · T04 · Storytelling reel renders end-to-end on the laptop")]
    public async Task Storytelling_Reel_Should_Render_Within_Budget_E2E()
    {
        var ct = new CancellationTokenSource(TimeSpan.FromMinutes(20)).Token;

        if (!await IsOrchestratorUpAsync(ct))
        {
            throw new SkipException(
                $"Orchestrator at {TierAEnvironment.OrchestratorBaseUrl} is not reachable. " +
                $"Bring the docker stack up (docker-compose up -d) before running Tier B.");
        }

        var (azurePlan, source) = await AzureChatScriptHelper
            .GetOrGenerateAsync(Topic, TargetDurationSec, "storytelling", BeatCount, ct);
        var plan = azurePlan ?? HardcodedFallbackPlan();
        var scriptSource = azurePlan is not null ? source : $"hardcoded-fallback ({source})";

        plan.Beats.Should().HaveCount(BeatCount, "long-form storytelling needs exactly 8 narrative beats");
        foreach (var b in plan.Beats)
        {
            b.Dialogue.Should().NotBeNullOrWhiteSpace();
            b.Visual.Should().NotBeNullOrWhiteSpace();
        }

        var (containerManifestPath, hostFinalMp4, manifest) = TierATestKit.BuildAndWriteManifest(
            TestId, plan, TargetDurationSec, ShotEngine.Parallax2_5D, VoiceSpeaker);

        var stage = await TierBAssetStager.StageAssetsAsync(
            TestId, plan, VoiceSpeaker, SarvamVoiceHelper.VoicePreset.Storytelling, TargetDurationSec, ct);
        stage.Keyframes.Should().Be(BeatCount);
        stage.Voices.Should().Be(BeatCount);

        // KAN-52 Editor Agent gate — single-speaker narration; R01 auto-skips,
        // R02 inactive. The gate still runs to log warnings (e.g. ambiguous
        // portraits) and to lock in the convention that every Tier B+ render
        // passes through it.
        EditorAgent.GateOrThrow(plan, _ => (VoiceSpeaker, SarvamVoiceHelper.VoicePreset.Storytelling));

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
        // Long-form tolerance widens slightly — 8 beats × 7.5 s + voice padding.
        durSec.Should().BeApproximately(TargetDurationSec, 3.0,
            "long-form duration must match the 60 s plan within ±3 s");
        bitrateKbps.Should().BeGreaterThan(100);

        await TierBTestKit.WriteSampleAndSidecarAsync(
            TestId, hostFinalMp4, manifest, scriptSource,
            TargetDurationSec, durSec, sw.Elapsed.TotalSeconds, bitrateKbps,
            result.VideoSha256!, Topic, ct);

        // Long-form first-run can be 1.6× Tier A; cached re-run still on a tighter
        // gate but loosened to 7 min for a 60 s reel (Tier A was 5 min for 30 s).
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
        Title: "The Legend of Ekalavya — A Forest-Born Archer",
        Beats: new()
        {
            new("longing",   "In a forest at the edge of Hastinapura, a young tribal boy named Ekalavya dreamed of becoming the greatest archer in the land.",
                              "Wide cinematic shot of a tribal boy in simple cloth standing at the edge of a misty forest at dawn, bow in hand, looking towards a distant palace, soft golden god-rays, painterly Mahabharata aesthetic, 8k.",
                              "PushIn"),
            new("rejection", "He travelled to the great Drona, master of weapons — but the guru, bound by court duty, turned him away.",
                              "Medium shot of guru Drona in royal robes shaking his head at a kneeling Ekalavya in palace gardens, royal architecture in soft focus, painterly warm tones.",
                              "PullOut"),
            new("resolve",   "Undefeated by refusal, Ekalavya returned to the forest, sculpted a clay statue of Drona, and bowed to it as his guru.",
                              "Close-up of small brown hands shaping a clay statue of Drona under a banyan tree, dappled forest light, painterly devotion.",
                              "PanLeft"),
            new("devotion",  "Day after day, season after season, he trained before the silent clay — every arrow loosed in the name of an absent master.",
                              "Time-lapse-feel still of Ekalavya drawing his bow at dawn, dusk, monsoon, and dry summer beside the clay Drona, forest cycles, painterly montage tone.",
                              "OrbitRight"),
            new("mastery",   "And the forest fell silent as his arrows began to thread the wind itself.",
                              "Hero shot of Ekalavya mid-draw, six arrows already in flight, leaves frozen mid-fall around him, painterly slow-motion realism.",
                              "PanRight"),
            new("encounter", "One day a stray dog wandered near the princes of Hastinapura — and barked. Seven arrows sealed its mouth without a drop of blood.",
                              "Close-up of a forest dog with arrows pinning its open jaws shut precisely, no harm done, princes Arjuna and Yudhishthira frozen in awe in the background, painterly mythic light.",
                              "PushIn"),
            new("ordeal",    "When Drona learned the boy had surpassed Arjuna, he asked the unthinkable — a guru-dakshina that would change everything.",
                              "Two-shot of guru Drona in saffron robes standing solemn under a banyan tree at golden hour, young Ekalavya kneeling before him with hands folded in respect, painterly devotional realism, soft amber light, mythic stillness, no harm depicted.",
                              "Crane"),
            new("grace",     "Ekalavya gave it without hesitation — for in his heart, devotion mattered more than victory, and Bharat would remember.",
                              "Hero portrait shot of Ekalavya silhouetted against a saffron sunset, bow lowered, the forest behind him glowing in remembrance, painterly devotional finale.",
                              "PullOut")
        });
}
