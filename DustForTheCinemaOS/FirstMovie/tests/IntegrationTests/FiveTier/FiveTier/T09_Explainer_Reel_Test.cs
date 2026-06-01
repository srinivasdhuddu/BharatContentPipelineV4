// Bharat Five-Tier Local Cinematic Epic — Tier C · T09 Explainer Reel.
//
// Story: 30-second single-speaker explainer — narrator (♀ arya) only,
// didactic but warm. Tests the Cinematic3D path with the most common
// real-world reel shape: ONE voice, multiple environments, rig-driven
// wide shots. Rules R01 (gender-lock) only fires with forceGenderLock
// in the gate; R02 (two-speaker) is a no-op for single-speaker reels.

using System.Diagnostics;
using SharedLibrary.Director;

namespace IntegrationTests.FiveTier;

[Trait("Tier", "C")]
[Trait("Story", "T09")]
public sealed class T09_Explainer_Reel_Test
{
    private const string TestId = "t09_explainer";
    private const string Topic =
        "A 30-second explainer reel: a warm female narrator walks the viewer through a single small idea — why a deep breath rewires a stressful moment — across five clear beats, opening with a hook, three explanatory beats, and a one-line takeaway.";
    private const double TargetDurationSec = 30.0;
    private const int    BeatCount         = 5;

    [Fact(DisplayName = "Tier C · T09 · Explainer reel renders end-to-end on the laptop (Cycles CUDA)")]
    public async Task Explainer_Reel_Should_Render_Within_Budget()
    {
        var ct = new CancellationTokenSource(TimeSpan.FromMinutes(45)).Token;

        if (!await IsOrchestratorUpAsync(ct))
        {
            throw new SkipException(
                $"Orchestrator at {TierAEnvironment.OrchestratorBaseUrl} is not reachable. " +
                $"Bring the docker stack up (docker-compose up -d) before running Tier C.");
        }

        var (azurePlan, source) = await AzureChatScriptHelper
            .GetOrGenerateAsync(Topic, TargetDurationSec, "explainer", BeatCount, ct);
        var plan = azurePlan ?? HardcodedFallbackPlan();
        var scriptSource = azurePlan is not null ? source : $"hardcoded-fallback ({source})";

        plan.Beats.Should().HaveCount(BeatCount);

        // Single-speaker — narrator throughout. R02 (two-speaker discipline)
        // is intrinsically a no-op for this shape.
        Func<int, (string Speaker, SarvamVoiceHelper.VoicePreset Preset)> beatVoice =
            _ => ("narrator", SarvamVoiceHelper.VoicePreset.Storytelling);

        // Env rotation — verify cache + the new /api/env timeout fix
        // by hitting all four pre-staged envs in sequence.
        Func<int, TierCBeatBinding> beatBinding = i => i switch
        {
            0 => new TierCBeatBinding("kurukshetra_dawn",   new[] { "narrator" }),
            1 => new TierCBeatBinding("chariot_interior",   new[] { "narrator" }),
            2 => new TierCBeatBinding("cosmic_form",        new[] { "narrator" }),
            3 => new TierCBeatBinding("kurukshetra",        new[] { "narrator" }),
            _ => new TierCBeatBinding("kurukshetra_dawn",   new[] { "narrator" }),
        };

        var (containerManifestPath, hostFinalMp4, manifest) = TierCTestKit.BuildAndWriteManifest(
            TestId, plan, TargetDurationSec, beatBinding, i => beatVoice(i).Speaker);

        var stage = await TierCAssetStager.StageAssetsPerBeatAsync(TestId, plan, beatVoice, ct);
        stage.Voices.Should().Be(BeatCount);

        EditorAgent.GateOrThrow(plan, beatVoice, bypassPortraitRules: true);

        var sw = Stopwatch.StartNew();
        var result = await TierCTestKit.CallRenderAsync(TestId, containerManifestPath, ct);
        sw.Stop();

        result.Success.Should().BeTrue(
            $"render must succeed; got stage={result.FailureStage} detail={result.FailureDetail}");
        result.VideoPath.Should().NotBeNullOrWhiteSpace();
        result.VideoSha256.Should().NotBeNullOrWhiteSpace();
        File.Exists(hostFinalMp4).Should().BeTrue();

        var (durSec, bitrateKbps, hasVideo, hasAudio) = await TierATestKit.FfprobeAsync(hostFinalMp4, ct);
        hasVideo.Should().BeTrue();
        hasAudio.Should().BeTrue();
        durSec.Should().BeApproximately(TargetDurationSec, 4.0);
        bitrateKbps.Should().BeGreaterThan(50);

        var beatDurations = Enumerable.Repeat(TargetDurationSec / BeatCount, BeatCount).ToArray();
        EditorAgent.PostRenderAuditOrThrow(TestId, BeatCount, TierAEnvironment.HostOutputRoot,
            beatSpeaker:        i => beatVoice(i).Item1,
            beatDurationsSec:   beatDurations,
            actualDurationSec:  durSec);

        await TierCTestKit.WriteSampleAndSidecarAsync(
            TestId, hostFinalMp4, manifest, scriptSource,
            TargetDurationSec, durSec, sw.Elapsed.TotalSeconds, bitrateKbps,
            result.VideoSha256!, Topic, ct);

        var sentinel = Path.Combine(TierCEnvironment.SamplesDir, $"{TestId}.first-run.flag");
        if (!File.Exists(sentinel))
        {
            await File.WriteAllTextAsync(sentinel,
                $"first-run wallTimeSec={sw.Elapsed.TotalSeconds:F1} at {DateTime.UtcNow:O}", ct);
        }
        else
        {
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

    private static TierABeatPlan HardcodedFallbackPlan() => new(
        Title: "Why one deep breath rewires a stressful moment",
        Beats: new()
        {
            // 0 — Hook.
            new("inviting",
                "When a stressful moment hits, your body has already chosen fight or flight — but a single deep breath quietly resets the whole circuit.",
                "Wide cinematic establishing shot of a sunlit dawn landscape, painterly photoreal style, warm golden light, no text.",
                "PullOut"),
            // 1 — Beat 1: what's happening biologically.
            new("clear",
                "A long inhale tells the body to act; a slow exhale tells the nervous system the danger has passed.",
                "Cinematic interior shot of a calm warm-lit room, painterly tone, gentle amber light, contemplative mood, no text.",
                "PushIn"),
            // 2 — Beat 2: the simple action.
            new("steady",
                "So the move is small: breathe in for four, hold for four, breathe out for six. Six is the magic number — that's where the calm signal lives.",
                "Cinematic wide shot of a vast cosmic-feeling sky with soft warm light radiating, painterly contemplative tone, no text.",
                "OrbitLeft"),
            // 3 — Beat 3: the result.
            new("warm",
                "Within a single round, the heart steadies, the jaw releases, and the moment becomes something you respond to — not something that runs you.",
                "Wide cinematic shot of a battlefield-scale plain at golden hour, painterly photoreal style, warm wide light, no text.",
                "PanRight"),
            // 4 — Takeaway.
            new("encouraging",
                "One slow breath, six counts out. That's the whole tool. Carry it everywhere — it never runs out of battery.",
                "Wide closing shot of a sunlit dawn landscape, painterly photoreal style, warm full-morning light, no text.",
                "Crane"),
        });
}
