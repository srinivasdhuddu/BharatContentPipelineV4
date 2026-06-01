// Bharat Five-Tier Local Cinematic Epic — Tier C shared base.
//
// Tier C = real 3D cinematic via BlenderWorker + Cycles CUDA on RTX 3070
// (KAN-27 / KAN-34 path). Differs from Tier A/B in three ways:
//
//   * The renderer dispatches each shot with engineOverride=Cinematic3D
//     to FirstMovieCinematic3DDispatcher, which calls
//     POST /api/blender/render/cinematic on the BlenderWorker sidecar.
//     Inputs are an environment .blend + N rigged character .blend files
//     pre-staged on the shared bharat_media volume (envs at
//     /app/media/environments/{envId}/template.blend, rigs at
//     /app/media/firstmovie/rigging/{characterId}.rigged.blend).
//
//   * No gpt-image keyframes are needed at content level — Cycles renders
//     the env+rigs directly. We still pre-stage 1×1 placeholder PNGs at
//     {OutputRoot}/keyframes/{beatId}.png so the renderer's File.Exists
//     guard skips /api/assetfactory/keyframe (saves ~5-15s / shot we'd
//     otherwise spend on gpt-image-1.5 calls that are never used).
//
//   * Each beat carries a per-shot EnvironmentId + Characters[] which are
//     placed into ShotEntry/DirectorBeat in the manifest. The dispatcher
//     reads those and resolves blend paths.
//
// Render budget knobs live as env vars on bharat_blender:
//   CYCLES_SAMPLES=1, CYCLES_RESOLUTION_PERCENTAGE=25  (smoke quality)
//   bump to 16 / 67 for shippable operator-watch cuts.

using System.Diagnostics;
using System.Net.Http.Json;
using System.Text.Json;
using SharedLibrary.Director;
using SharedLibrary.FirstMovie;

namespace IntegrationTests.FiveTier;

internal static class TierCEnvironment
{
    public static string SamplesDir =>
        Path.Combine(TierAEnvironment.RepoRoot, "samples", "tier-c");

    public static string ScriptCacheDir =>
        Path.Combine(SamplesDir, ".cache", "scripts");
}

/// <summary>
/// Per-beat (envId, characters[]) carrier — Tier C plans bind a 3D scene
/// (env + rig set) to each beat in addition to the standard dialogue/visual.
/// </summary>
internal sealed record TierCBeatBinding(
    string EnvironmentId,
    IReadOnlyList<string> Characters);

internal sealed record TierCManifestSidecar(
    string TestId,
    string Tier,
    string Topic,
    string ScriptSource,
    string Engine,
    string RenderTier,
    int BeatCount,
    double TargetDurationSec,
    double MeasuredDurationSec,
    double WallTimeSec,
    long FileBytes,
    int BitrateKbps,
    string VideoSha256,
    string CreatedAtUtc,
    string CinemaOsLine);

/// <summary>
/// Tier C asset stager — pre-stages voices (real Sarvam audio per beat) and
/// 1×1 placeholder keyframes (so the renderer's File.Exists guards skip
/// /api/voice/synth and /api/assetfactory/keyframe, saving paid-API cycles
/// and wall time we'd spend producing assets the Cinematic3D dispatcher
/// never reads).
/// </summary>
internal static class TierCAssetStager
{
    public sealed record StageReport(int Voices, int PlaceholderKeyframes, double WallTimeSec);

    // Smallest valid PNG: 1×1 transparent pixel. The Cinematic3D dispatcher
    // never reads keyframes; we only need File.Exists() to short-circuit
    // the /api/assetfactory/keyframe round-trip in the orchestrator.
    private static readonly byte[] OnePxTransparentPng = new byte[]
    {
        0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A,
        0x00, 0x00, 0x00, 0x0D, 0x49, 0x48, 0x44, 0x52,
        0x00, 0x00, 0x00, 0x01, 0x00, 0x00, 0x00, 0x01,
        0x08, 0x06, 0x00, 0x00, 0x00, 0x1F, 0x15, 0xC4,
        0x89, 0x00, 0x00, 0x00, 0x0D, 0x49, 0x44, 0x41,
        0x54, 0x78, 0x9C, 0x63, 0x00, 0x01, 0x00, 0x00,
        0x05, 0x00, 0x01, 0x0D, 0x0A, 0x2D, 0xB4, 0x00,
        0x00, 0x00, 0x00, 0x49, 0x45, 0x4E, 0x44, 0xAE,
        0x42, 0x60, 0x82
    };

    /// <summary>
    /// Stage assets for a Tier C reel. <paramref name="beatVoice"/> returns
    /// the (speaker, preset) tuple per beat — narrator/krishna/arjuna for T7,
    /// narrator-only for T9, etc. Voices are real Sarvam-synthesised wavs;
    /// keyframes are 1×1 placeholders.
    /// </summary>
    public static async Task<StageReport> StageAssetsPerBeatAsync(
        string testId, TierABeatPlan plan,
        Func<int, (string Speaker, SarvamVoiceHelper.VoicePreset Preset)> beatVoice,
        CancellationToken ct)
    {
        var outRoot = TierAEnvironment.HostOutputRoot;
        var keyframeDir = Path.Combine(outRoot, "keyframes");
        var voiceDir    = Path.Combine(outRoot, "voice");
        Directory.CreateDirectory(keyframeDir);
        Directory.CreateDirectory(voiceDir);

        var sw = Stopwatch.StartNew();
        int voiceCount = 0, kfCount = 0;

        for (int i = 0; i < plan.Beats.Count; i++)
        {
            var beat = plan.Beats[i];
            var beatId = $"{testId}_b{i + 1:D2}";

            // Real voice per beat — drives R04 SourceVoiceGender + R04b
            // MuxedSegmentGender audits in EditorAgent.
            var (speaker, preset) = beatVoice(i);
            var wavPath = Path.Combine(voiceDir, $"{beatId}.wav");
            await SarvamVoiceHelper.GenerateVoiceAsync(beat.Dialogue, speaker, preset, wavPath, ct);
            voiceCount++;

            // Placeholder keyframe — bypasses /api/assetfactory/keyframe.
            var pngPath = Path.Combine(keyframeDir, $"{beatId}.png");
            if (!File.Exists(pngPath))
                await File.WriteAllBytesAsync(pngPath, OnePxTransparentPng, ct);
            kfCount++;
        }

        sw.Stop();
        return new StageReport(voiceCount, kfCount, sw.Elapsed.TotalSeconds);
    }
}

/// <summary>
/// Tier C manifest builder + orchestrator caller + ffprobe + sample sidecar.
/// Mirrors TierATestKit but writes per-shot EnvironmentId + Characters and
/// pins ShotEngine.Cinematic3D on every shot.
/// </summary>
internal static class TierCTestKit
{
    private static readonly HttpClient Http = new()
    {
        BaseAddress = new Uri(TierAEnvironment.OrchestratorBaseUrl),
        // Cycles CUDA on a 3070 takes minutes per shot at smoke quality and
        // far longer at shippable quality — give the test plenty of headroom.
        // Per-test wall-time gates live in each Tier C reel.
        Timeout = TimeSpan.FromMinutes(60)
    };

    /// <summary>
    /// Build a Cinematic3D manifest with per-beat (envId, characters[]) bindings.
    /// </summary>
    public static (string containerManifestPath, string hostFinalMp4Path, FirstMovieManifest manifest)
        BuildAndWriteManifest(
            string testId, TierABeatPlan plan, double targetDurationSec,
            Func<int, TierCBeatBinding> beatBinding,
            Func<int, string> beatSpeaker)
    {
        var beatSec = targetDurationSec / plan.Beats.Count;

        var directorBeats = plan.Beats.Select((b, i) =>
        {
            var bind = beatBinding(i);
            return new DirectorBeat(
                Id: $"{testId}_b{i + 1:D2}",
                SceneId: $"{testId}_s01",
                Kind: "visual",
                Emotion: b.Emotion ?? "neutral",
                DurationSec: beatSec,
                Speaker: beatSpeaker(i),
                Characters: bind.Characters,
                DialogueText: b.Dialogue,
                ActionDescription: null,
                VisualDescription: b.Visual,
                EnvironmentId: bind.EnvironmentId);
        }).ToArray();

        var shots = directorBeats.Select((b, i) =>
        {
            var bind = beatBinding(i);
            return new ShotEntry(
                Index: i,
                BeatId: b.Id,
                SceneId: b.SceneId,
                Engine: ShotEngine.Cinematic3D,
                Shot: ShotType.Wide,
                Lens: Lens.Standard35mm,
                Camera: ParseCamera(plan.Beats[i].Camera),
                Lighting: "natural",
                DurationSec: beatSec,
                VoiceSpeaker: beatSpeaker(i),
                LipSync: false,
                Emotion: b.Emotion,
                BgmMood: BgmMood.Calm,
                CutToNext: CutStyle.HardCut,
                EnvironmentId: bind.EnvironmentId,
                Characters: bind.Characters,
                Dialogue: b.DialogueText,
                Notes: null);
        }).ToArray();

        var planId = $"plan_{testId}_{DateTime.UtcNow:yyyyMMddHHmmss}";
        var bundleHash = AzureChatScriptHelper.Sha256(
            string.Join("|", directorBeats.Select(b => b.Id + ":" + b.DialogueText + ":" + b.EnvironmentId)));
        var shotPlan = new ShotPlan(planId, testId, targetDurationSec, shots, bundleHash);

        var speakers = directorBeats.Select(b => b.Speaker)
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Distinct()
            .ToArray();

        var bundle = new FirstMovieScriptBundle(
            ScriptId: testId,
            Title: plan.Title,
            Genre: FirstMovieGenre.LongFormMythologyDialogue,
            TotalDurationSec: targetDurationSec,
            Speakers: speakers!,
            Beats: directorBeats);

        var analysis = new ScriptAnalysis(
            ScriptId: testId,
            TotalBeats: directorBeats.Length,
            TotalScenes: 1,
            TotalDurationSec: targetDurationSec,
            DialogueRatio: 1.0,
            Density: Array.Empty<BeatDensityPoint>(),
            EmotionArc: Array.Empty<EmotionArcPoint>(),
            SpeakerBalance: speakers!
                .Select(s => new SpeakerShare(s!,
                    targetDurationSec * directorBeats.Count(b => b.Speaker == s) / directorBeats.Length,
                    (double)directorBeats.Count(b => b.Speaker == s) / directorBeats.Length))
                .ToArray(),
            Pacing: new[] { new ScenePacing($"{testId}_s01", directorBeats.Length, targetDurationSec, beatSec) });

        var manifest = new FirstMovieManifest(
            ScriptId: testId,
            PlanId: planId,
            CognitiveBundleHash: bundleHash,
            RenderTier: "Standard",
            TotalDurationSec: targetDurationSec,
            ShotCount: shots.Length,
            Plan: shotPlan,
            Analysis: analysis,
            CreatedAtUtc: DateTime.UtcNow.ToString("O"),
            Bundle: bundle,
            // Tier C does not use the parallax composer; UseSinglePlane is
            // a parallax-only flag and is ignored on Cinematic3D shots.
            RenderOptions: null);

        var manifestFileName = $"{testId}-manifest.json";
        var hostManifestPath = Path.Combine(TierAEnvironment.HostOutputRoot, manifestFileName);
        Directory.CreateDirectory(TierAEnvironment.HostOutputRoot);
        File.WriteAllText(hostManifestPath, JsonSerializer.Serialize(manifest, JsonOpts.Camel));

        var containerManifestPath = $"{TierAEnvironment.OrchestratorContainerOutputRoot}/{manifestFileName}";
        var hostFinalMp4 = Path.Combine(TierAEnvironment.HostOutputRoot, $"{testId}.mp4");
        return (containerManifestPath, hostFinalMp4, manifest);
    }

    private static CameraMove ParseCamera(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return CameraMove.PushIn;
        return Enum.TryParse<CameraMove>(raw.Trim(), ignoreCase: true, out var m) ? m : CameraMove.PushIn;
    }

    public static async Task<RenderResponseEnvelope> CallRenderAsync(
        string testId, string containerManifestPath, CancellationToken ct)
    {
        var body = new
        {
            manifestPath   = containerManifestPath,
            outputFileName = $"{testId}.mp4",
            forceRebuild   = false,
            engineOverride = ShotEngine.Cinematic3D.ToString(),
            renderTier     = "Standard"
        };
        using var resp = await Http.PostAsJsonAsync("/api/firstmovie/render", body, JsonOpts.Camel, ct);
        var text = await resp.Content.ReadAsStringAsync(ct);
        if (!resp.IsSuccessStatusCode)
            throw new Xunit.Sdk.XunitException(
                $"POST /api/firstmovie/render returned {(int)resp.StatusCode}: {text}");
        return JsonSerializer.Deserialize<RenderResponseEnvelope>(text, JsonOpts.Camel)
               ?? throw new Xunit.Sdk.XunitException("render response deserialised to null");
    }

    public static async Task WriteSampleAndSidecarAsync(
        string testId, string sourceMp4, FirstMovieManifest manifest,
        string scriptSource, double targetDurationSec, double measuredDurationSec,
        double wallTimeSec, int bitrateKbps, string videoSha, string topic,
        CancellationToken ct)
    {
        Directory.CreateDirectory(TierCEnvironment.SamplesDir);
        var destMp4 = Path.Combine(TierCEnvironment.SamplesDir, $"{testId}.mp4");
        File.Copy(sourceMp4, destMp4, overwrite: true);

        var fileBytes = new FileInfo(destMp4).Length;
        var sidecar = new TierCManifestSidecar(
            TestId: testId,
            Tier: "C",
            Topic: topic,
            ScriptSource: scriptSource,
            Engine: "Cinematic3D",
            RenderTier: manifest.RenderTier,
            BeatCount: manifest.ShotCount,
            TargetDurationSec: targetDurationSec,
            MeasuredDurationSec: measuredDurationSec,
            WallTimeSec: wallTimeSec,
            FileBytes: fileBytes,
            BitrateKbps: bitrateKbps,
            VideoSha256: videoSha,
            CreatedAtUtc: DateTime.UtcNow.ToString("O"),
            CinemaOsLine: "One laptop, three rigs, four environments — and Cycles renders the cosmic form on a 3070.");
        await File.WriteAllTextAsync(
            Path.Combine(TierCEnvironment.SamplesDir, $"{testId}.manifest.json"),
            JsonSerializer.Serialize(sidecar, JsonOpts.Camel), ct);
    }
}
