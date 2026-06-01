// Bharat Five-Tier Local Cinematic Epic — Tier C · T07 Mythology Reel.
//
// Story: 30-second mythology reel — three speakers, three rigs, four
// environments. Narrator (♀ arya) opens and closes; Krishna (♂ elder,
// abhilash) and Arjuna (♂ young, hitesh) hold a 3-beat dialogue between.
//
// What's new vs Tier A / Tier B:
//   * Real Cycles CUDA renders — each beat is a Blender headless render
//     of {env_blend, [character_rigs]} composed by compose_cinematic_scene.py
//     on bharat_blender (RTX 3070, KAN-34 path).
//   * No gpt-image keyframes drive the on-screen face — the rigs do. We
//     pre-stage 1×1 placeholder PNGs to satisfy the orchestrator's File.Exists
//     guard for /api/assetfactory/keyframe.
//   * Editor Agent V3.1 ladder runs with bypassPortraitRules=true: R01/R02
//     don't translate to rig-driven shots (the dispatcher enforces
//     speaker→rig 1:1 at the orchestrator boundary). R03/R04/R04b/R05 still
//     fire on the produced artefacts — same defect-coverage as Tier A/B.
//
// Cinema OS dream: drop a 30-second Gita scene any time, watch the laptop
// render Krishna and Arjuna at Kurukshetra in real cinematic 3D — no cloud,
// no creative SaaS bill, just the GPU that's already in the box.

using System.Diagnostics;
using SharedLibrary.Director;

namespace IntegrationTests.FiveTier;

[Trait("Tier", "C")]
[Trait("Story", "T07")]
public sealed class T07_Mythology_Reel_Test
{
    private const string TestId = "t07_mythology";
    private const string Topic =
        "A 30-second mythology reel: a warm female narrator opens at dawn on the Kurukshetra battlefield; Arjuna voices doubt, Krishna answers with quiet wisdom about duty without attachment; the narrator closes with a line on dharma for the present age.";
    private const double TargetDurationSec = 30.0;
    private const int    BeatCount         = 5;

    [Fact(DisplayName = "Tier C · T07 · Mythology reel renders end-to-end on the laptop (Cycles CUDA)")]
    public async Task Mythology_Reel_Should_Render_Within_Budget_E2E()
    {
        // Cycles CUDA at smoke quality (CYCLES_SAMPLES=1, RES=25%) takes a
        // few minutes per shot; first-cut Tier C cold path is generous.
        var ct = new CancellationTokenSource(TimeSpan.FromMinutes(45)).Token;

        if (!await IsOrchestratorUpAsync(ct))
        {
            throw new SkipException(
                $"Orchestrator at {TierAEnvironment.OrchestratorBaseUrl} is not reachable. " +
                $"Bring the docker stack up (docker-compose up -d) before running Tier C.");
        }

        var (azurePlan, source) = await AzureChatScriptHelper
            .GetOrGenerateAsync(Topic, TargetDurationSec, "mythology", BeatCount, ct);
        var plan = azurePlan ?? HardcodedFallbackPlan();
        var scriptSource = azurePlan is not null ? source : $"hardcoded-fallback ({source})";

        plan.Beats.Should().HaveCount(BeatCount);

        // Per-beat speaker (3-speaker pattern: narrator opens/closes,
        // krishna+arjuna alternate in the middle).
        Func<int, (string Speaker, SarvamVoiceHelper.VoicePreset Preset)> beatVoice = i => i switch
        {
            0 => ("narrator", SarvamVoiceHelper.VoicePreset.Storytelling),
            1 => ("arjuna",   SarvamVoiceHelper.VoicePreset.PodcastHost),   // young male
            2 => ("krishna",  SarvamVoiceHelper.VoicePreset.PodcastGuest),  // elder male
            3 => ("arjuna",   SarvamVoiceHelper.VoicePreset.PodcastHost),
            _ => ("narrator", SarvamVoiceHelper.VoicePreset.Storytelling),
        };

        // Per-beat scene binding (env + characters in the rig stage).
        // The narrator beats still need at least one rig in the scene
        // (FirstMovieRenderer falls back to "narrator" when Characters[]
        // is empty — that's a conscious wide-shot fallback). We pin it
        // explicitly here to keep the plan honest.
        Func<int, TierCBeatBinding> beatBinding = i => i switch
        {
            0 => new TierCBeatBinding("kurukshetra_dawn",   new[] { "narrator" }),
            1 => new TierCBeatBinding("chariot_interior",   new[] { "arjuna",  "krishna" }),
            2 => new TierCBeatBinding("cosmic_form",        new[] { "krishna", "arjuna"  }),
            3 => new TierCBeatBinding("chariot_interior",   new[] { "arjuna",  "krishna" }),
            _ => new TierCBeatBinding("kurukshetra",        new[] { "narrator" }),
        };

        // Build manifest with engine=Cinematic3D pinned per shot.
        var (containerManifestPath, hostFinalMp4, manifest) = TierCTestKit.BuildAndWriteManifest(
            TestId, plan, TargetDurationSec, beatBinding, i => beatVoice(i).Speaker);

        // Stage assets — real Sarvam voices per beat + 1×1 placeholder pngs.
        var stage = await TierCAssetStager.StageAssetsPerBeatAsync(TestId, plan, beatVoice, ct);
        stage.Voices.Should().Be(BeatCount);

        // KAN-62 Editor Agent gate — Tier C bypasses R01/R02 (portrait
        // rules don't apply when rigs replace gpt-image faces).
        EditorAgent.GateOrThrow(plan, beatVoice, bypassPortraitRules: true);

        var sw = Stopwatch.StartNew();
        var result = await TierCTestKit.CallRenderAsync(TestId, containerManifestPath, ct);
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
        durSec.Should().BeApproximately(TargetDurationSec, 4.0,
            "mythology reel duration must match the 30 s plan within ±4 s");
        bitrateKbps.Should().BeGreaterThan(50,
            "Cycles smoke-quality (1 sample / 25%) renders carry low bitrate; bump to 16-sample/67% before operator-watch");

        // Editor Agent post-render audit ladder (Tier C inherits all 4 audits):
        //   R03 FreshnessAudit       — disk-timestamp invariant
        //   R04 SourceVoiceGender    — F0-classify each voice/{beatId}.wav
        //   R04b MuxedSegmentGender  — slice mp4 + reclassify
        //   R05 PlanCoverage         — sum(beat durations) ≈ actual duration
        var beatDurations = Enumerable.Repeat(TargetDurationSec / BeatCount, BeatCount).ToArray();
        EditorAgent.PostRenderAuditOrThrow(TestId, BeatCount, TierAEnvironment.HostOutputRoot,
            beatSpeaker:        i => beatVoice(i).Item1,
            beatDurationsSec:   beatDurations,
            actualDurationSec:  durSec);

        await TierCTestKit.WriteSampleAndSidecarAsync(
            TestId, hostFinalMp4, manifest, scriptSource,
            TargetDurationSec, durSec, sw.Elapsed.TotalSeconds, bitrateKbps,
            result.VideoSha256!, Topic, ct);

        // First-run / cached-run wall-time gate. Tier C cold path with
        // Cycles CUDA at smoke quality is on the order of 10-15 minutes
        // for a 30 s reel (5 shots × ~2-3 min/shot). Cached re-runs hit
        // the orchestrator's File.Exists guards and finish in seconds.
        var sentinel = Path.Combine(TierCEnvironment.SamplesDir, $"{TestId}.first-run.flag");
        if (!File.Exists(sentinel))
        {
            await File.WriteAllTextAsync(sentinel,
                $"first-run wallTimeSec={sw.Elapsed.TotalSeconds:F1} at {DateTime.UtcNow:O}", ct);
        }
        else
        {
            // Cached re-run must be fast (no Cycles work).
            sw.Elapsed.TotalMinutes.Should().BeLessThan(2.0,
                $"cached re-run must finish under 2 min when all shots are on disk (was {sw.Elapsed.TotalMinutes:F2} min)");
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

    // 5-beat fallback for use when Azure chat is unavailable.
    // Visual prompts are intentionally rig-aware — they describe the rigged
    // character's pose / framing, not a 2D portrait, since Cycles renders
    // the rig directly. R01/R02 are bypassed for Tier C anyway.
    private static TierABeatPlan HardcodedFallbackPlan() => new(
        Title: "Krishna and Arjuna at Kurukshetra",
        Beats: new()
        {
            // 0 — Narrator opens, dawn on Kurukshetra.
            new("solemn",
                "On the dawn of the great war at Kurukshetra, between two armies, a charioteer and a warrior pause — and the conversation that has shaped a civilisation begins.",
                "Wide cinematic establishing shot of the Kurukshetra battlefield at first light, golden mist rising over the plain, far silhouettes of two armies, painterly photoreal style, warm sunrise lighting, no text.",
                "PullOut"),
            // 1 — Arjuna voices doubt.
            new("anguished",
                "I do not see how victory, that is bought with the lives of my own kin, can be called a victory.",
                "Medium two-shot inside a war chariot at dawn, young male warrior Arjuna lowering his bow, elder male charioteer Krishna at the reins, soft amber chariot interior light, painterly cinematic tone.",
                "PushIn"),
            // 2 — Krishna answers with cosmic gravitas.
            new("steady",
                "Do your duty without clinging to its fruit. The Self is neither slayer nor slain — it neither acts nor is acted upon.",
                "Cinematic shot of an elder male sage Krishna in a vast cosmic form, soft golden light radiating, painterly contemplative tone, the warrior Arjuna small in the foreground listening.",
                "OrbitLeft"),
            // 3 — Arjuna receives, resolved.
            new("resolved",
                "My doubt is gone. I will act — and I will act for the order of the world, not for the reward.",
                "Medium two-shot inside the chariot, young male warrior Arjuna lifting his bow with steady eyes, elder male charioteer Krishna's calm hand on his shoulder, warm chariot light.",
                "PanRight"),
            // 4 — Narrator closes.
            new("warm",
                "Five thousand years on, the question still arrives at every duty: act — but for what?",
                "Wide cinematic closing shot of the Kurukshetra battlefield, sun fully risen, warm golden hour wash, painterly photoreal style, no text.",
                "Crane"),
        });
}
