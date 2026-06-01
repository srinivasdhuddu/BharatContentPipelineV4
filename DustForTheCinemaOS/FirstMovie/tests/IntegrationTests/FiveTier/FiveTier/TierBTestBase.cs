// Bharat Five-Tier Local Cinematic Epic — Tier B shared base.
//
// Tier B = same image-animation engine as Tier A (Parallax2_5D over a single
// gpt-image-1.5 keyframe per beat), but **long-form narrative** content:
//
//   * T04 Storytelling — 60s, 8 beats, single warm narrator
//   * T05 Podcast      — 90s, 10 beats, two voices alternating (host + guest)
//   * T06 History      — 60s, 8 beats, single gravitas narrator, period-piece
//
// Tier B reuses the Tier A primitives wholesale:
//   AzureChatScriptHelper, AzureImageHelper, SarvamVoiceHelper,
//   TierATestKit (build manifest, call /api/firstmovie/render, ffprobe).
//
// What's new here:
//   * TierBEnvironment      — separate samples/tier-b/ output root + script cache.
//   * TierBAssetStager      — per-beat (speaker, preset) staging for T05 podcast.
//   * TierBTestKit.WriteSample — same sidecar shape, dropped under tier-b/.
//
// Cinema OS dream: the news-tile, devotional-tile, motivational-tile (Tier A),
// storytelling-tile, podcast-tile, history-tile (Tier B) all share the same
// router and the same laptop. Six tiles, one cognitive arc.

using System.Diagnostics;
using System.Text.Json;
using SharedLibrary.Director;
using SharedLibrary.FirstMovie;

namespace IntegrationTests.FiveTier;

internal static class TierBEnvironment
{
    // Same orchestrator + voice service as Tier A — the engine doesn't change.
    public static string SamplesDir =>
        Path.Combine(TierAEnvironment.RepoRoot, "samples", "tier-b");

    public static string ScriptCacheDir =>
        Path.Combine(SamplesDir, ".cache", "scripts");
}

/// <summary>
/// Per-beat (speaker, preset) staging — needed for T05 Podcast where the host
/// and guest alternate on each beat. Reuses AzureImageHelper + SarvamVoiceHelper
/// directly so the disk caches stay shared with Tier A.
/// </summary>
internal static class TierBAssetStager
{
    /// <summary>Single-speaker stager (T04, T06). Mirrors TierAAssetStager.</summary>
    public static async Task<TierAAssetStager.StageReport> StageAssetsAsync(
        string testId, TierABeatPlan plan, string voiceSpeaker,
        SarvamVoiceHelper.VoicePreset voicePreset,
        double targetDurationSec,
        CancellationToken ct)
        => await TierAAssetStager.StageAssetsAsync(
            testId, plan, voiceSpeaker, voicePreset, targetDurationSec, ct);

    /// <summary>
    /// Per-beat speaker dispatcher. <paramref name="beatVoice"/> returns the
    /// (speaker, preset) tuple per beat index — used by the podcast reel to
    /// alternate host/guest. The keyframe path is unchanged.
    ///
    /// **Cache-invalidation guard (KAN-57)**: writes a per-beat fingerprint
    /// sidecar (`{samples}/.cache/{testId}.assets.json`) of
    /// `{speaker, pace, pitch, dialogueSha, visualSha}` and on entry compares
    /// the new fingerprints against the saved set. Any beat whose tuple
    /// changed → purge that beat's `voice/`, `keyframes/`, `parallax/`,
    /// `shots/` artefacts plus the final `{testId}.mp4` so the orchestrator
    /// cannot silently reuse a stale shot mp4 (the v1 → v2 ♀-voice-in-mp4
    /// defect mode). Editor Agent's plan-time gate caught the *intent*
    /// mismatch; this guard catches the *artefact* mismatch.
    /// </summary>
    public static async Task<TierAAssetStager.StageReport> StageAssetsPerBeatAsync(
        string testId, TierABeatPlan plan,
        Func<int, (string Speaker, SarvamVoiceHelper.VoicePreset Preset)> beatVoice,
        double targetDurationSec, CancellationToken ct)
    {
        var outRoot = TierAEnvironment.HostOutputRoot;
        var keyframeDir = Path.Combine(outRoot, "keyframes");
        var voiceDir    = Path.Combine(outRoot, "voice");
        var parallaxDir = Path.Combine(outRoot, "parallax");
        var shotsDir    = Path.Combine(outRoot, "shots");
        Directory.CreateDirectory(keyframeDir);
        Directory.CreateDirectory(voiceDir);

        // Pre-compute the fingerprint set for this run.
        var fresh = new BeatFingerprint[plan.Beats.Count];
        for (int i = 0; i < plan.Beats.Count; i++)
        {
            var (speaker, preset) = beatVoice(i);
            fresh[i] = new BeatFingerprint(
                BeatId:      $"{testId}_b{i + 1:D2}",
                Speaker:     speaker,
                Pace:        preset.Pace,
                Pitch:       preset.Pitch,
                DialogueSha: ShortSha(plan.Beats[i].Dialogue),
                VisualSha:   ShortSha(plan.Beats[i].Visual));
        }

        // Compare against the saved fingerprint and purge stale per-beat
        // artefacts. If ANY beat changed we also nuke the final mp4 because
        // concat would otherwise be skipped by the orchestrator's File.Exists.
        var sidecarPath = AssetSidecarPath(testId);
        var prior = TryReadSidecar(sidecarPath);
        bool anyChanged = false;
        for (int i = 0; i < fresh.Length; i++)
        {
            var priorBeat = prior?.Beats?.FirstOrDefault(b => b.BeatId == fresh[i].BeatId);
            if (priorBeat is null || !priorBeat.Equals(fresh[i]))
            {
                anyChanged = true;
                PurgeBeatArtefacts(fresh[i].BeatId, voiceDir, keyframeDir, parallaxDir, shotsDir);
            }
        }
        if (anyChanged) PurgeFinalMp4(outRoot, testId);

        var sw = Stopwatch.StartNew();
        int keyCount = 0, voiceCount = 0;

        for (int i = 0; i < plan.Beats.Count; i++)
        {
            var beat = plan.Beats[i];
            var beatId = fresh[i].BeatId;

            var pngPath = Path.Combine(keyframeDir, $"{beatId}.png");
            await AzureImageHelper.GenerateKeyframeAsync(
                beat.Visual, $"{testId}-{i}", pngPath, ct);
            keyCount++;

            var (speaker, preset) = beatVoice(i);
            var wavPath = Path.Combine(voiceDir, $"{beatId}.wav");
            await SarvamVoiceHelper.GenerateVoiceAsync(
                beat.Dialogue, speaker, preset, wavPath, ct);
            voiceCount++;
        }

        sw.Stop();
        WriteSidecar(sidecarPath, new AssetSidecar(testId, DateTime.UtcNow.ToString("O"), fresh));
        return new TierAAssetStager.StageReport(keyCount, voiceCount, sw.Elapsed.TotalSeconds);
    }

    // ── Cache-invalidation sidecar helpers (KAN-57) ────────────────────────

    private sealed record BeatFingerprint(
        string BeatId, string Speaker, double Pace, double Pitch,
        string DialogueSha, string VisualSha);

    private sealed record AssetSidecar(string TestId, string SavedAtUtc, BeatFingerprint[] Beats);

    private static string AssetSidecarPath(string testId)
    {
        var dir = Path.Combine(TierBEnvironment.SamplesDir, ".cache");
        Directory.CreateDirectory(dir);
        return Path.Combine(dir, $"{testId}.assets.json");
    }

    private static AssetSidecar? TryReadSidecar(string path)
    {
        try
        {
            if (!File.Exists(path)) return null;
            return JsonSerializer.Deserialize<AssetSidecar>(File.ReadAllText(path));
        }
        catch { return null; }
    }

    private static void WriteSidecar(string path, AssetSidecar s)
    {
        File.WriteAllText(path, JsonSerializer.Serialize(s,
            new JsonSerializerOptions { WriteIndented = true }));
    }

    private static string ShortSha(string s)
    {
        var bytes = System.Security.Cryptography.SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes(s ?? ""));
        return Convert.ToHexString(bytes, 0, 8); // 16 hex chars — plenty for invalidation
    }

    private static void PurgeBeatArtefacts(string beatId, string voiceDir,
        string keyframeDir, string parallaxDir, string shotsDir)
    {
        TryDelete(Path.Combine(voiceDir,    $"{beatId}.wav"));
        TryDelete(Path.Combine(keyframeDir, $"{beatId}.png"));
        TryDelete(Path.Combine(parallaxDir, $"{beatId}.silent.mp4"));
        TryDelete(Path.Combine(parallaxDir, $"{beatId}.mp4"));
        TryDelete(Path.Combine(shotsDir,    $"{beatId}.mp4"));
    }

    private static void PurgeFinalMp4(string outRoot, string testId)
    {
        // NOTE: do NOT purge the manifest json — `TierATestKit.BuildAndWriteManifest`
        // writes it before this stager runs in the test, and the orchestrator
        // needs it to load the plan. We only invalidate the rendered mp4 so the
        // concat step re-runs against the fresh shot mp4s.
        TryDelete(Path.Combine(outRoot, $"{testId}.mp4"));
    }

    private static void TryDelete(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); } catch { /* best-effort */ }
    }
}

/// <summary>
/// Tier B variant of the sample sidecar writer — drops the mp4 + json under
/// samples/tier-b/ so the operator can browse the two tier dirs side-by-side.
/// </summary>
internal static class TierBTestKit
{
    public static async Task WriteSampleAndSidecarAsync(
        string testId, string sourceMp4, FirstMovieManifest manifest,
        string scriptSource, double targetDurationSec, double measuredDurationSec,
        double wallTimeSec, int bitrateKbps, string videoSha, string topic,
        CancellationToken ct)
    {
        Directory.CreateDirectory(TierBEnvironment.SamplesDir);
        var destMp4 = Path.Combine(TierBEnvironment.SamplesDir, $"{testId}.mp4");
        File.Copy(sourceMp4, destMp4, overwrite: true);

        var fileBytes = new FileInfo(destMp4).Length;
        var sidecar = new TierAManifestSidecar(
            TestId: testId,
            Tier: "B",
            Topic: topic,
            ScriptSource: scriptSource,
            Engine: "Parallax2_5D",
            RenderTier: manifest.RenderTier,
            BeatCount: manifest.ShotCount,
            TargetDurationSec: targetDurationSec,
            MeasuredDurationSec: measuredDurationSec,
            WallTimeSec: wallTimeSec,
            FileBytes: fileBytes,
            BitrateKbps: bitrateKbps,
            VideoSha256: videoSha,
            CreatedAtUtc: DateTime.UtcNow.ToString("O"),
            CinemaOsLine: "Long-form on a laptop — the same router that ships a 30-second news reel ships a 90-second podcast at zero marginal cost.");
        await File.WriteAllTextAsync(
            Path.Combine(TierBEnvironment.SamplesDir, $"{testId}.manifest.json"),
            JsonSerializer.Serialize(sidecar, JsonOpts.Camel), ct);
    }
}
