using System.Globalization;
using SharedLibrary.Models;
using SharedLibrary.Models.World;

namespace OrchestratorService.Services.Cinematic;

/// <summary>
/// Lightweight in-proc RenderIR builder used by <c>VideoStageExecutor</c> when the job
/// was created with <c>RenderMode.Parallax2_5D</c> / <c>Cinematic</c> / <c>Full</c>.
///
/// Bypasses the full TimelineService + SceneIntelligence chain (which requires a fully
/// populated <c>WorldState</c>) and assembles a minimal but valid <c>RenderIR</c> from
/// data already materialised by earlier pipeline stages:
///   • N scene image files on the shared <c>/app/media</c> volume (from MediaService)
///   • one voice audio file (from VoiceService)
///   • optional BGM file (from MediaService when BGM selection stage runs)
///
/// The resulting IR is consumed by <see cref="CinematicRenderService"/>'s
/// <c>FfmpegCommandBuilder</c>, which applies Ken-Burns zoom + parallax per scene and
/// mixes the voice track — producing a genuinely cinematic MP4 instead of a static
/// Shotstack slideshow.
/// </summary>
public static class CinematicRenderIRBuilder
{
    private const string IR_VERSION = "1.0";
    private const int    OUT_WIDTH  = 1920;
    private const int    OUT_HEIGHT = 1080;
    private const int    OUT_FPS    = 30;

    /// <summary>
    /// Assemble a <see cref="RenderIR"/> from scene images + voice audio + optional BGM.
    /// Scenes are evenly distributed across <paramref name="voiceDurationSec"/>, each
    /// lane=0 with a parallax factor alternating 0.95↔1.05 to give subtle depth motion.
    /// </summary>
    /// <param name="scenes">Scene images ordered by scene number.</param>
    /// <param name="voiceFilePath">Absolute path to the voice audio file (inside /app/media).</param>
    /// <param name="voiceDurationSec">Total narration duration from VoiceService.</param>
    /// <param name="bgmFilePath">Optional BGM file path; omitted from audio graph when null.</param>
    public static RenderIR Build(
        IReadOnlyList<SceneImageResult> scenes,
        string voiceFilePath,
        double voiceDurationSec,
        string? bgmFilePath)
    {
        if (scenes is null || scenes.Count == 0)
            throw new ArgumentException("At least one scene image is required.", nameof(scenes));
        if (string.IsNullOrWhiteSpace(voiceFilePath))
            throw new ArgumentException("Voice file path is required.", nameof(voiceFilePath));
        if (voiceDurationSec <= 0)
            throw new ArgumentException("Voice duration must be positive.", nameof(voiceDurationSec));

        var totalMs       = (long)Math.Round(voiceDurationSec * 1000);
        var perSceneMs    = Math.Max(2000, totalMs / scenes.Count); // min 2s per scene
        var orderedScenes = scenes.OrderBy(s => s.SceneNumber).ToList();

        // ── Inputs: one per scene image + one voice + optional BGM ───────────────
        var inputs = new List<RenderInput>(capacity: scenes.Count + 2);

        for (int i = 0; i < orderedScenes.Count; i++)
        {
            var scene = orderedScenes[i];
            inputs.Add(new RenderInput(
                Id:          $"img_{i:D4}",
                Kind:        "image",
                Path:        scene.LocalFilePath,
                ContentHash: HashFor(scene.LocalFilePath, scene.SceneNumber)));
        }

        inputs.Add(new RenderInput(
            Id:          "voice_0000",
            Kind:        "audio",
            Path:        voiceFilePath,
            ContentHash: HashFor(voiceFilePath, -1)));

        string? bgmInputId = null;
        if (!string.IsNullOrWhiteSpace(bgmFilePath) && File.Exists(bgmFilePath))
        {
            bgmInputId = "music_0000";
            inputs.Add(new RenderInput(
                Id:          bgmInputId,
                Kind:        "audio",
                Path:        bgmFilePath,
                ContentHash: HashFor(bgmFilePath, -2)));
        }

        // ── Layers: each scene is one image layer ────────────────────────────────
        // lane=0 puts all scenes on the same visual track; FfmpegCommandBuilder
        // chains them with overlay so startMs + durMs controls when each appears.
        // parallax alternates so every other scene drifts L↔R for depth feel.
        var layers = new List<RenderLayer>(capacity: orderedScenes.Count);
        for (int i = 0; i < orderedScenes.Count; i++)
        {
            var startMs  = i * perSceneMs;
            var durMs    = (i == orderedScenes.Count - 1)
                ? Math.Max(perSceneMs, totalMs - startMs) // last scene absorbs remainder
                : perSceneMs;
            var parallax = 0.95 + 0.10 * (i % 2); // 0.95 or 1.05

            layers.Add(new RenderLayer(
                Order:   i,
                InputId: $"img_{i:D4}",
                Params:  new Dictionary<string, string>
                {
                    ["lane"]     = "0",
                    ["startMs"]  = startMs.ToString(CultureInfo.InvariantCulture),
                    ["durMs"]    = durMs.ToString(CultureInfo.InvariantCulture),
                    ["action"]   = "still",
                    ["easing"]   = "linear",
                    ["parallax"] = parallax.ToString("F2", CultureInfo.InvariantCulture),
                    ["anchor"]   = "center",
                }));
        }

        // ── Filters: empty (renderer uses Ken-Burns defaults from its config) ────
        var filters = new List<RenderFilter>();

        // ── Audio graph: voice always primary; BGM optional ──────────────────────
        var audio = new RenderAudioGraph(
            VoiceInputIds: new[] { "voice_0000" },
            SfxInputIds:   Array.Empty<string>(),
            MusicInputId:  bgmInputId);

        var output = new RenderOutput(
            WidthPx:   OUT_WIDTH,
            HeightPx:  OUT_HEIGHT,
            Fps:       OUT_FPS,
            Codec:     "h264",
            Container: "mp4");

        return new RenderIR(
            Version: IR_VERSION,
            Inputs:  inputs,
            Layers:  layers,
            Filters: filters,
            Audio:   audio,
            Output:  output);
    }

    /// <summary>Deterministic surrogate hash for dedup (FfmpegCommandBuilder uses this key).</summary>
    private static string HashFor(string path, int tag)
    {
        // Use path+tag so two scenes pointing to the same file would still be treated
        // as a single input (desirable for dedup), while still being unique across roles.
        var key = $"{path}#{tag}";
        var bytes = System.Text.Encoding.UTF8.GetBytes(key);
        var hash  = System.Security.Cryptography.SHA256.HashData(bytes);
        return Convert.ToHexString(hash).ToLowerInvariant()[..16];
    }
}
