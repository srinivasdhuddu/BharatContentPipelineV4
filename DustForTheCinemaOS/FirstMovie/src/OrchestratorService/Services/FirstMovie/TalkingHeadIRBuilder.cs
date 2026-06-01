// Cinema OS Phase X · M.1b.3 (KAN-18) — ShotPlan -> talking-head RenderIR translator.
//
// Takes a ShotPlan (from MotionDirector) plus per-beat keyframe and voice clip
// paths and emits a backend-agnostic RenderIR whose every shot is a talking-head
// clip: one image input + one voice input, time-aligned to the cumulative
// duration of preceding shots.
//
// Determinism contract:
//   • Inputs are emitted in shot index order.
//   • Input ids are stable: img_{index:D4}, voice_{index:D4}, music_0000.
//   • ContentHash = SHA-256 hex (16 chars) over a fixed key string per role.
//   • Layer Params are dictionary-stable; the same ShotPlan + same paths must
//     hash identically across reruns.
//
// This is the planner-only step. The actual lipsync animation happens inside
// the LipSyncAnimatorService sidecar (KAN-20); this builder records, per shot,
// the (keyframe, voice) pair plus a "lipsync" flag derived from the ShotEntry
// so the downstream renderer/animator can fan out the work.

using System.Globalization;
using SharedLibrary.Director;
using SharedLibrary.FirstMovie;
using SharedLibrary.Models.World;

namespace OrchestratorService.Services.FirstMovie;

public static class TalkingHeadIRBuilder
{
    private const string IR_VERSION = "1.0";
    private const int    OUT_WIDTH  = 1920;
    private const int    OUT_HEIGHT = 1080;
    private const int    OUT_FPS    = 30;

    /// <summary>
    /// Build a talking-head RenderIR from a director ShotPlan plus per-beat
    /// keyframe and voice clip paths.
    /// </summary>
    /// <param name="bundle">Canonical script bundle (used only for sanity checks).</param>
    /// <param name="plan">ShotPlan — one entry per beat, ordered by index.</param>
    /// <param name="keyframesByBeatId">
    /// Map beatId -> absolute path of the still keyframe PNG for that beat.
    /// Must contain a key for every shot in the plan.
    /// </param>
    /// <param name="voiceClipsByBeatId">
    /// Map beatId -> absolute path of the per-beat voice clip WAV.
    /// Must contain a key for every shot in the plan whose VoiceSpeaker is non-null.
    /// </param>
    /// <param name="bgmPath">Optional BGM file path; muted if null/missing.</param>
    public static RenderIR Build(
        FirstMovieScriptBundle bundle,
        ShotPlan plan,
        IReadOnlyDictionary<string, string> keyframesByBeatId,
        IReadOnlyDictionary<string, string> voiceClipsByBeatId,
        string? bgmPath = null)
    {
        ArgumentNullException.ThrowIfNull(bundle);
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(keyframesByBeatId);
        ArgumentNullException.ThrowIfNull(voiceClipsByBeatId);

        if (plan.Shots is null || plan.Shots.Count == 0)
            throw new ArgumentException("ShotPlan must contain at least one shot.", nameof(plan));

        // Verify total duration matches the bundle's contract (KAN-9 #5 dry check).
        var sumDur = plan.Shots.Sum(s => s.DurationSec);
        if (Math.Abs(sumDur - bundle.TotalDurationSec) > 0.001)
            throw new InvalidOperationException(
                $"Plan total duration {sumDur:F3}s != bundle {bundle.TotalDurationSec:F3}s — refusing to build IR.");

        var shots = plan.Shots.OrderBy(s => s.Index).ToList();

        // ── Inputs ──────────────────────────────────────────────────────────
        var inputs = new List<RenderInput>(capacity: shots.Count * 2 + 1);

        foreach (var shot in shots)
        {
            if (!keyframesByBeatId.TryGetValue(shot.BeatId, out var keyframePath) || string.IsNullOrWhiteSpace(keyframePath))
                throw new InvalidOperationException($"Missing keyframe for beat {shot.BeatId}.");

            inputs.Add(new RenderInput(
                Id:          $"img_{shot.Index:D4}",
                Kind:        "image",
                Path:        keyframePath,
                ContentHash: HashFor("img", shot.BeatId, keyframePath)));
        }

        foreach (var shot in shots)
        {
            // Beats with no speaker (e.g. pure visual transitions) have no voice clip.
            if (string.IsNullOrWhiteSpace(shot.VoiceSpeaker)) continue;

            if (!voiceClipsByBeatId.TryGetValue(shot.BeatId, out var voicePath) || string.IsNullOrWhiteSpace(voicePath))
                throw new InvalidOperationException($"Missing voice clip for beat {shot.BeatId} (speaker={shot.VoiceSpeaker}).");

            inputs.Add(new RenderInput(
                Id:          $"voice_{shot.Index:D4}",
                Kind:        "audio",
                Path:        voicePath,
                ContentHash: HashFor("voice", shot.BeatId, voicePath)));
        }

        string? bgmInputId = null;
        if (!string.IsNullOrWhiteSpace(bgmPath) && File.Exists(bgmPath))
        {
            bgmInputId = "music_0000";
            inputs.Add(new RenderInput(
                Id:          bgmInputId,
                Kind:        "audio",
                Path:        bgmPath,
                ContentHash: HashFor("music", "_", bgmPath)));
        }

        // ── Layers (one per shot, time-aligned) ─────────────────────────────
        var layers = new List<RenderLayer>(capacity: shots.Count);
        long cursorMs = 0;
        for (int i = 0; i < shots.Count; i++)
        {
            var shot     = shots[i];
            var startMs  = cursorMs;
            var durMs    = (long)Math.Round(shot.DurationSec * 1000);
            cursorMs    += durMs;

            // Stable, deterministic dictionary order via SortedList copied to Dictionary.
            // Keys are ASCII; ordering is by ordinal — identical between runs.
            var p = new SortedDictionary<string, string>(StringComparer.Ordinal)
            {
                ["lane"]         = "0",
                ["startMs"]      = startMs.ToString(CultureInfo.InvariantCulture),
                ["durMs"]        = durMs.ToString(CultureInfo.InvariantCulture),
                ["beatId"]       = shot.BeatId,
                ["sceneId"]      = shot.SceneId,
                ["engine"]       = shot.Engine.ToString(),
                ["shotType"]     = shot.Shot.ToString(),
                ["lens"]         = shot.Lens.ToString(),
                ["camera"]       = shot.Camera.ToString(),
                ["lighting"]     = shot.Lighting ?? string.Empty,
                ["voiceSpeaker"] = shot.VoiceSpeaker ?? string.Empty,
                ["voiceInputId"] = string.IsNullOrWhiteSpace(shot.VoiceSpeaker) ? string.Empty : $"voice_{shot.Index:D4}",
                ["lipsync"]      = shot.LipSync ? "1" : "0",
                ["emotion"]      = shot.Emotion ?? string.Empty,
                ["bgmMood"]      = shot.BgmMood.ToString(),
                ["cutToNext"]    = shot.CutToNext.ToString(),
                ["action"]       = "talking-head",
                ["anchor"]       = "center",
                ["easing"]       = "linear",
            };

            layers.Add(new RenderLayer(
                Order:   i,
                InputId: $"img_{shot.Index:D4}",
                Params:  new Dictionary<string, string>(p, StringComparer.Ordinal)));
        }

        // Cross-check: total layer duration matches plan total.
        var totalLayerMs = layers.Sum(l => long.Parse(l.Params["durMs"], CultureInfo.InvariantCulture));
        var expectedMs   = (long)Math.Round(plan.TotalDurationSec * 1000);
        if (totalLayerMs != expectedMs)
            throw new InvalidOperationException(
                $"Layer total {totalLayerMs}ms != plan total {expectedMs}ms.");

        // ── Audio graph: every speaker beat contributes one voice input ─────
        var voiceIds = shots
            .Where(s => !string.IsNullOrWhiteSpace(s.VoiceSpeaker))
            .OrderBy(s => s.Index)
            .Select(s => $"voice_{s.Index:D4}")
            .ToList();

        var audio = new RenderAudioGraph(
            VoiceInputIds: voiceIds,
            SfxInputIds:   Array.Empty<string>(),
            MusicInputId:  bgmInputId);

        var output = new RenderOutput(
            WidthPx:   OUT_WIDTH,
            HeightPx:  OUT_HEIGHT,
            Fps:       OUT_FPS,
            Codec:     "h264",
            Container: "mp4");

        // ── Filters: empty (KAN-22 will inject loudnorm + sidechaincompress) ─
        var filters = new List<RenderFilter>();

        return new RenderIR(
            Version: IR_VERSION,
            Inputs:  inputs,
            Layers:  layers,
            Filters: filters,
            Audio:   audio,
            Output:  output);
    }

    /// <summary>
    /// Total layer-duration check. Used by tests + sanity assertions.
    /// </summary>
    public static long TotalDurationMs(RenderIR ir)
    {
        long sum = 0;
        foreach (var l in ir.Layers)
        {
            if (l.Params.TryGetValue("durMs", out var s) &&
                long.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out var ms))
            {
                sum += ms;
            }
        }
        return sum;
    }

    private static string HashFor(string role, string beatId, string path)
    {
        var key = $"{role}|{beatId}|{path}";
        var bytes = System.Text.Encoding.UTF8.GetBytes(key);
        var hash  = System.Security.Cryptography.SHA256.HashData(bytes);
        return Convert.ToHexString(hash).ToLowerInvariant()[..16];
    }
}
