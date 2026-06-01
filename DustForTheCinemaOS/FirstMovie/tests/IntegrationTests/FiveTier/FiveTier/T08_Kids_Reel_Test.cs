// Bharat Five-Tier Local Cinematic Epic — Tier C · T08 Kids Reel.
//
// Story: 30-second kid-friendly reel — warm female narrator (♀ arya)
// frames a tiny hero's lesson; the kid hero (rig=arjuna, repurposed as a
// young curious child) speaks two beats in the middle. Two-speaker pattern,
// gentle Storytelling preset throughout.
//
// Why this exercises the pipeline differently from T07:
//   * Two speakers, two rigs (vs T07's three speakers, three rigs).
//   * Friendly / didactic narrative — a real "explain a value through a
//     small story" use-case parents would actually press play on.
//   * Different env rotation (no battlefield) — verifies the env build
//     cache + apigateway /api/env timeout fix landed in this branch.

using System.Diagnostics;
using SharedLibrary.Director;

namespace IntegrationTests.FiveTier;

[Trait("Tier", "C")]
[Trait("Story", "T08")]
public sealed class T08_Kids_Reel_Test
{
    private const string TestId = "t08_kids";
    private const string Topic =
        "A 30-second kids reel: a warm female narrator opens with a tiny hero's question; the curious child wonders aloud about a small kindness; the narrator answers with a gentle story-lesson; the child responds with delight; the narrator closes with the moral.";
    private const double TargetDurationSec = 30.0;
    private const int    BeatCount         = 5;

    [Fact(DisplayName = "Tier C · T08 · Kids reel renders end-to-end on the laptop (Cycles CUDA)")]
    public async Task Kids_Reel_Should_Render_Within_Budget_E2E()
    {
        var ct = new CancellationTokenSource(TimeSpan.FromMinutes(45)).Token;

        if (!await IsOrchestratorUpAsync(ct))
        {
            throw new SkipException(
                $"Orchestrator at {TierAEnvironment.OrchestratorBaseUrl} is not reachable. " +
                $"Bring the docker stack up (docker-compose up -d) before running Tier C.");
        }

        var (azurePlan, source) = await AzureChatScriptHelper
            .GetOrGenerateAsync(Topic, TargetDurationSec, "kids", BeatCount, ct);
        var plan = azurePlan ?? HardcodedFallbackPlan();
        var scriptSource = azurePlan is not null ? source : $"hardcoded-fallback ({source})";

        plan.Beats.Should().HaveCount(BeatCount);

        // 2-speaker pattern: narrator opens/middle/closes; kid (arjuna rig)
        // speaks two beats. PodcastGuest preset on the kid keeps Sarvam
        // tonality friendly and curious.
        Func<int, (string Speaker, SarvamVoiceHelper.VoicePreset Preset)> beatVoice = i => i switch
        {
            0 => ("narrator", SarvamVoiceHelper.VoicePreset.Storytelling),
            1 => ("arjuna",   SarvamVoiceHelper.VoicePreset.PodcastGuest),
            2 => ("narrator", SarvamVoiceHelper.VoicePreset.Storytelling),
            3 => ("arjuna",   SarvamVoiceHelper.VoicePreset.PodcastGuest),
            _ => ("narrator", SarvamVoiceHelper.VoicePreset.Storytelling),
        };

        // Env rotation that avoids battlefield/cosmic envs — kid-safe vibes.
        // We re-use kurukshetra_dawn purely as a "wide outdoor at dawn" plate
        // (it's the friendliest looking dawn env we've staged); chariot_interior
        // doubles as a "warm enclosed space" for the kid's curiosity beats.
        Func<int, TierCBeatBinding> beatBinding = i => i switch
        {
            0 => new TierCBeatBinding("kurukshetra_dawn",   new[] { "narrator" }),
            1 => new TierCBeatBinding("chariot_interior",   new[] { "arjuna",  "narrator" }),
            2 => new TierCBeatBinding("kurukshetra_dawn",   new[] { "narrator" }),
            3 => new TierCBeatBinding("chariot_interior",   new[] { "arjuna",  "narrator" }),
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
        Title: "The Tiny Hero and the Kindness",
        Beats: new()
        {
            // 0 — Narrator opens, sunny meadow at dawn.
            new("warm",
                "Once, a small hero with a big heart wondered what the bravest kindness in the whole world could possibly be.",
                "Wide friendly establishing shot of a sunlit meadow at dawn with golden light, gentle painterly children's-book style, soft pastel palette, no text.",
                "PullOut"),
            // 1 — Kid asks the question.
            new("curious",
                "Is it bigger to share my last sweet, or to forgive a friend who broke my favourite toy?",
                "Medium close cinematic shot of a young curious child seated cross-legged inside a warm cozy room, head tilted in wonder, soft amber lamp light, children's-book painterly tone.",
                "PushIn"),
            // 2 — Narrator answers with the small story.
            new("kind",
                "A wise grandmother once said: the bravest kindness is the one no one will see, the one you do when no one is watching.",
                "Wide cinematic shot of a sunlit meadow with a gentle path winding into golden grass, soft painterly children's-book style, warm dawn glow.",
                "OrbitLeft"),
            // 3 — Kid lights up with delight.
            new("delighted",
                "So the bravest kindness is a quiet one — a little secret between me and the world!",
                "Medium cinematic shot of the same young child smiling brightly inside the warm room, eyes sparkling, soft amber lamp light, painterly children's-book tone.",
                "PanRight"),
            // 4 — Narrator closes with the moral.
            new("warm",
                "And so the smallest kindness, done quietly, became the biggest hero in the whole wide world.",
                "Wide closing shot of the sunlit meadow at full morning, warm golden light over rolling green grass, gentle painterly children's-book style, no text.",
                "Crane"),
        });
}
