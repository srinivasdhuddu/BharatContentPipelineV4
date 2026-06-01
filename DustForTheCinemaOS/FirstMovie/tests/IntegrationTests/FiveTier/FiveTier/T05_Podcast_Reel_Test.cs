// Bharat Five-Tier Local Cinematic Epic — Tier B · T05 Podcast Reel.
//
// Story: 90-second podcast reel — two voices alternating across 10 beats.
// Speakers: Host (narrator / Anushka, conversational) + Guest (krishna /
// Vidya, contemplative). Topic: a friendly conversation about the Bhagavad
// Gita's relevance to a 21st-century Bharat techie.
//
// What's new vs Tier A / T04 / T06:
//   * Per-beat speaker dispatch — even beats are Host, odd beats are Guest.
//     Each gets its own gpt-image keyframe and its own Sarvam voice with
//     its own preset. The renderer's File.Exists guard sees both sets of
//     wavs already on disk and dispatches straight to Parallax2_5D.
//   * Visual lock per-speaker — each speaker reuses *their own* portrait
//     keyframe across their beats so the host stays the host and the guest
//     stays the guest visually. This is the "podcast cut" aesthetic.
//
// Cinema OS dream: drop a 90-second podcast trailer for any topic, watch the
// router synthesise the two voices on the laptop, watch the same engine that
// shipped a 30s news reel hold a two-voice conversation for three times as
// long. The OS earns its podcast tile.

using System.Diagnostics;
using SharedLibrary.Director;

namespace IntegrationTests.FiveTier;

[Trait("Tier", "B")]
[Trait("Story", "T05")]
public sealed class T05_Podcast_Reel_Test
{
    private const string TestId = "t05_podcast";
    private const string Topic =
        "A friendly podcast conversation: a young Bharat techie asks an elder why the Bhagavad Gita still matters in a world of AI agents, and the elder replies — in the language of code, dharma, and quiet wisdom.";
    private const double TargetDurationSec = 90.0;
    private const int BeatCount = 10;          // 5 host + 5 guest, alternating
    private const string HostSpeaker  = "arjuna";    // male/young (hitesh) — portrait+voice gender lock
    private const string GuestSpeaker = "krishna";   // male/warm-wise (abhilash)

    // Locked portraits — do NOT trust LLM-generated visuals for the two
    // anchor frames; the Editor-Agent gate (KAN-Editor-Epic) will eventually
    // assert this rule automatically. Until then, the test owns it.
    private const string HostPortrait =
        "Cinematic medium shot of a clean-shaven young Bharat male tech podcast host, late twenties, casual saffron kurta over a tee, headphones around the neck, microphone in front, warm studio amber key-light, painterly photoreal style, kind confident eyes, 8k, no text, no logos.";
    private const string GuestPortrait =
        "Cinematic medium shot of an elder Bharat male scholar with kind eyes and silver beard, simple cream shawl, microphone in front, warm studio amber light, painterly photoreal style, gentle gravitas, 8k, no text, no logos.";

    [Fact(DisplayName = "Tier B · T05 · Podcast reel renders end-to-end on the laptop")]
    public async Task Podcast_Reel_Should_Render_Within_Budget()
    {
        var ct = new CancellationTokenSource(TimeSpan.FromMinutes(25)).Token;

        if (!await IsOrchestratorUpAsync(ct))
        {
            throw new SkipException(
                $"Orchestrator at {TierAEnvironment.OrchestratorBaseUrl} is not reachable. " +
                $"Bring the docker stack up (docker-compose up -d) before running Tier B.");
        }

        var (azurePlan, source) = await AzureChatScriptHelper
            .GetOrGenerateAsync(Topic, TargetDurationSec, "podcast", BeatCount, ct);
        var plan = azurePlan ?? HardcodedFallbackPlan();
        var scriptSource = azurePlan is not null ? source : $"hardcoded-fallback ({source})";

        plan.Beats.Should().HaveCount(BeatCount, "a 90s host/guest podcast needs exactly 10 alternating beats");
        foreach (var b in plan.Beats)
        {
            b.Dialogue.Should().NotBeNullOrWhiteSpace();
            b.Visual.Should().NotBeNullOrWhiteSpace();
        }

        // Per-speaker visual lock with EXPLICIT gender-matched portraits.
        // We override the LLM's beat 0 & beat 1 visuals to remove any chance
        // of host/guest gender mismatch with the voice (defect logged after
        // first T05 watch — two male portraits but female narrator voice).
        var hostVisual  = HostPortrait;
        var guestVisual = GuestPortrait;
        for (int i = 0; i < plan.Beats.Count; i++)
        {
            var locked = (i % 2 == 0) ? hostVisual : guestVisual;
            plan.Beats[i] = plan.Beats[i] with { Visual = locked };
        }

        // Manifest: single VoiceSpeaker hint (host) — the orchestrator's
        // File.Exists guard skips re-synth for every beat anyway since both
        // host + guest wavs are pre-staged.
        var (containerManifestPath, hostFinalMp4, manifest) = TierATestKit.BuildAndWriteManifest(
            TestId, plan, TargetDurationSec, ShotEngine.Parallax2_5D, HostSpeaker);

        // Per-beat dispatch: even index → host (Anushka, PodcastHost preset),
        // odd index → guest (Vidya, PodcastGuest preset).
        Func<int, (string, SarvamVoiceHelper.VoicePreset)> beatVoice = i => (i % 2 == 0)
            ? (HostSpeaker,  SarvamVoiceHelper.VoicePreset.PodcastHost)
            : (GuestSpeaker, SarvamVoiceHelper.VoicePreset.PodcastGuest);

        var stage = await TierBAssetStager.StageAssetsPerBeatAsync(
            TestId, plan, beatVoice, TargetDurationSec, ct);
        stage.Keyframes.Should().Be(BeatCount);
        stage.Voices.Should().Be(BeatCount);

        // KAN-52 Editor Agent gate — multi-speaker, in-character mode.
        // R01 GenderLock + R02 TwoSpeaker both auto-fire. With the host
        // switched to arjuna(♂) and the guest pinned to krishna(♂) and the
        // hardcoded ♂ portraits, the gate must pass. If the original T05 v1
        // ever regresses (♀ narrator + ♂ portraits), the gate fails fast
        // before any render minute is burned.
        EditorAgent.GateOrThrow(plan, beatVoice);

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
        durSec.Should().BeApproximately(TargetDurationSec, 4.0,
            "podcast duration must match the 90 s plan within ±4 s");
        bitrateKbps.Should().BeGreaterThan(100);

        // KAN-57/59/60 Editor Agent post-render audit ladder:
        //   R03 FreshnessAudit       — disk-timestamp invariant
        //   R04 SourceVoiceGender    — F0-classify each voice/{beatId}.wav
        //   R04b MuxedSegmentGender  — extract each beat slice from the
        //                              final mp4 and re-classify, catching
        //                              right-wav-wrong-slot concat bugs that
        //                              R04 alone cannot see (the actual v1→v2
        //                              T05 defect mode at content level)
        //   R05 PlanCoverage         — sum(beat durations) ≈ actual duration
        var beatDurations = Enumerable.Repeat(TargetDurationSec / BeatCount, BeatCount).ToArray();
        EditorAgent.PostRenderAuditOrThrow(TestId, BeatCount, TierAEnvironment.HostOutputRoot,
            beatSpeaker:        i => beatVoice(i).Item1,
            beatDurationsSec:   beatDurations,
            actualDurationSec:  durSec);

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
            // 90s reel + two-voice synthesis = looser cached gate, still on a
            // laptop budget. 9 minutes is generous and forces visibility if
            // anything regresses.
            sw.Elapsed.TotalMinutes.Should().BeLessThan(9.0,
                $"cached re-run must honour the 9-min Tier B podcast budget (was {sw.Elapsed.TotalMinutes:F2} min)");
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

    // 10 alternating beats: even = Host, odd = Guest.
    private static TierABeatPlan HardcodedFallbackPlan() => new(
        Title: "Code & Karma — A Gita Conversation",
        Beats: new()
        {
            // 0 — Host (open)
            new("curious",   "Welcome back to Code and Karma. Today, the Gita meets the AI age — and our guest knows both.",
                              "Cinematic medium shot of a young Bharat tech podcast host in a warm-lit modern studio, casual kurta, headphones around the neck, microphone in front, soft amber key-light, painterly photoreal style, 8k.",
                              "PushIn"),
            // 1 — Guest (greet)
            new("warm",      "Namaste. The Gita is older than every framework you know — and somehow still ships in production.",
                              "Cinematic medium shot of an elder Bharat scholar with kind eyes and silver beard in a warm-lit modern studio, simple shawl, microphone in front, soft amber light, painterly photoreal style, 8k.",
                              "PullOut"),
            // 2 — Host (question)
            new("inquisitive", "So when the world is full of agents writing code on their own, why does an ancient text still matter?",
                              "Same host shot, leaning slightly in towards the mic, thoughtful expression, painterly warm tones.",
                              "PanRight"),
            // 3 — Guest (answer)
            new("steady",    "Because every line of code still asks the same question the Gita asks — what is your duty when the outcome is uncertain?",
                              "Same guest shot, hands gently raised in explanation, soft chiaroscuro on the face, painterly contemplative tone.",
                              "OrbitRight"),
            // 4 — Host (deepen)
            new("engaged",   "Karma yoga for a code review — act, but don't cling to the merge.",
                              "Same host shot, warm laugh just escaping, eyes crinkled, painterly warmth.",
                              "PanLeft"),
            // 5 — Guest (build)
            new("gentle",    "Exactly. Arjuna's bow trembled, your cursor hesitates — the doubt is the same. The dharma is the same.",
                              "Same guest shot, soft smile, head tilted slightly, painterly stillness.",
                              "OrbitLeft"),
            // 6 — Host (turn)
            new("focused",   "And what about the modern temptation — to outsource our judgement to the model?",
                              "Same host shot, leaning back, contemplative, painterly soft amber.",
                              "PushIn"),
            // 7 — Guest (caution)
            new("grounded",  "The model can compute. Only you can choose. The Gita tells the warrior — your dharma is yours alone.",
                              "Same guest shot, looking directly at camera, gentle gravitas, painterly intimacy.",
                              "PushIn"),
            // 8 — Host (close)
            new("grateful",  "Code as karma, karma as code — that's the line we'll carry into the week. Thank you, sir.",
                              "Same host shot, hands joined in a small namaste, warm grin, painterly closing tone.",
                              "PullOut"),
            // 9 — Guest (bless)
            new("blessing",  "May your branches always merge cleanly — and your dharma, even sooner.",
                              "Same guest shot, namaste gesture, soft saffron rim-light, painterly final frame.",
                              "Crane")
        });
}
