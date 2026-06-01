using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using SharedLibrary.Intelligence.VideoLab;
using SharedLibrary.Slideshow.Providers;

namespace SharedLibrary.Slideshow.Compositor;

/// <summary>
/// INNOVATION-LOCK Phase 1.7 — compositor manifest + driver.
///
/// The compositor takes:
///   - a signed SlideshowRecipe,
///   - an image-bytes map (shotIndex -&gt; png bytes),
///   - a voice-bytes map (shotIndex -&gt; pcm bytes + sample rate),
/// and produces a CompositorManifest: a deterministic plan (image inputs,
/// voice inputs, ffmpeg filter graph, output path). The manifest itself
/// is hashed with Blake2b so two runs of the same recipe + same provider
/// outputs produce a byte-equal manifest.
///
/// IFfmpegRunner is the seam to actual ffmpeg.exe. A FakeFfmpegRunner is
/// shipped for tests / CI; a real RealFfmpegRunner can be wired later
/// without changing this code path.
/// </summary>
public sealed record CompositorManifest(
    string JobId,
    string OutputMp4Path,
    int Width,
    int Height,
    int FrameRate,
    IReadOnlyList<CompositorImageInput> Images,
    IReadOnlyList<CompositorVoiceInput> Voices,
    string FilterGraph,
    string ManifestHashBlake2b);

public sealed record CompositorImageInput(
    int ShotIndex,
    string ImagePath,
    double StartSeconds,
    double EndSeconds,
    KenBurnsRect StartRect,
    KenBurnsRect EndRect);

public sealed record CompositorVoiceInput(
    int ShotIndex,
    string VoicePath,
    double StartSeconds,
    double EndSeconds);

public interface IFfmpegRunner
{
    Task<FfmpegRunResult> RunAsync(CompositorManifest manifest, CancellationToken ct = default);
}

public sealed record FfmpegRunResult(bool Success, string Mp4ContentHashBlake2b, string Reason);

public static class SlideshowCompositor
{
    private const string Ns = "VL.cog.slideshow.compositor";
    private const int Width = 1920;
    private const int Height = 1080;
    private const int FrameRate = 30;

    /// <summary>
    /// Build a deterministic compositor manifest for the given recipe + asset
    /// bytes. Files are written under workDir so ffmpeg can read them; paths
    /// are relative to keep the manifest hash machine-independent.
    /// </summary>
    public static CompositorManifest BuildManifest(
        SlideshowRecipe recipe,
        IReadOnlyDictionary<int, byte[]> imageBytesByShot,
        IReadOnlyDictionary<int, byte[]> voicePcmByShot,
        string workDir)
    {
        if (recipe is null) throw new ArgumentNullException(nameof(recipe));
        if (imageBytesByShot is null) throw new ArgumentNullException(nameof(imageBytesByShot));
        if (voicePcmByShot is null) throw new ArgumentNullException(nameof(voicePcmByShot));
        if (string.IsNullOrWhiteSpace(workDir)) throw new ArgumentException("workDir required.", nameof(workDir));

        Directory.CreateDirectory(workDir);

        var images = new List<CompositorImageInput>(recipe.Plan.Shots.Count);
        var voices = new List<CompositorVoiceInput>(recipe.Plan.Shots.Count);

        for (int i = 0; i < recipe.Plan.Shots.Count; i++)
        {
            var shot = recipe.Plan.Shots[i];
            var voice = recipe.Voice[i];

            string imgRel = $"img_{i:D4}.png";
            string voiceRel = $"voice_{i:D4}.pcm";
            File.WriteAllBytes(Path.Combine(workDir, imgRel), imageBytesByShot[i]);
            File.WriteAllBytes(Path.Combine(workDir, voiceRel), voicePcmByShot[i]);

            images.Add(new CompositorImageInput(i, imgRel, voice.StartSeconds, voice.EndSeconds, shot.StartRect, shot.EndRect));
            voices.Add(new CompositorVoiceInput(i, voiceRel, voice.StartSeconds, voice.EndSeconds));
        }

        string filterGraph = BuildFilterGraph(recipe);
        string outputRel = $"final_{recipe.JobId}.mp4";

        // Hash everything except the final hash field.
        var preliminary = new CompositorManifest(
            JobId: recipe.JobId,
            OutputMp4Path: outputRel,
            Width: Width,
            Height: Height,
            FrameRate: FrameRate,
            Images: images,
            Voices: voices,
            FilterGraph: filterGraph,
            ManifestHashBlake2b: "");

        byte[] payload = CanonicalJson(preliminary);
        var hash = Blake2bHash.Hash(payload, 32);
        return preliminary with { ManifestHashBlake2b = Convert.ToHexString(hash.Digest) };
    }

    public static byte[] CanonicalJson(CompositorManifest m)
    {
        var stripped = m with { ManifestHashBlake2b = "" };
        var opts = new JsonSerializerOptions
        {
            WriteIndented = false,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
        {
            JsonSerializer.Serialize(w, stripped, opts);
        }
        return ms.ToArray();
    }

    private static string BuildFilterGraph(SlideshowRecipe recipe)
    {
        // Deterministic ffmpeg filter graph: zoompan per image with start/end
        // crop derived from KenBurnsRect, concatenated in shot order, with
        // voice mixed and captions overlaid via subtitles=...vtt later.
        var sb = new StringBuilder();
        var ci = CultureInfo.InvariantCulture;
        for (int i = 0; i < recipe.Plan.Shots.Count; i++)
        {
            var s = recipe.Plan.Shots[i];
            double zStart = Width / s.StartRect.Width;
            double zEnd = Width / s.EndRect.Width;
            int frames = (int)Math.Round(s.DurationSeconds * FrameRate);
            sb.Append(ci, $"[{i}:v]");
            sb.Append(ci, $"zoompan=z='if(eq(on\\,1)\\,{zStart:F4}\\,zoom+({zEnd:F4}-{zStart:F4})/{frames})':");
            sb.Append(ci, $"x='{s.StartRect.X:F1}+({s.EndRect.X:F1}-{s.StartRect.X:F1})*on/{frames}':");
            sb.Append(ci, $"y='{s.StartRect.Y:F1}+({s.EndRect.Y:F1}-{s.StartRect.Y:F1})*on/{frames}':");
            sb.Append(ci, $"d={frames}:s={Width}x{Height}:fps={FrameRate}");
            sb.Append(ci, $"[v{i}];");
        }
        for (int i = 0; i < recipe.Plan.Shots.Count; i++) sb.Append(ci, $"[v{i}]");
        sb.Append(ci, $"concat=n={recipe.Plan.Shots.Count}:v=1:a=0[vout]");
        return sb.ToString();
    }

    public static async Task<SlideshowRenderOutcome> RenderAsync(
        SlideshowRecipe recipe,
        IImageProvider images,
        IVoiceProvider voices,
        IFfmpegRunner runner,
        string workDir,
        CancellationToken ct = default)
    {
        var imgBytes = new Dictionary<int, byte[]>();
        var imgReasons = new List<string>();
        var voiceBytes = new Dictionary<int, byte[]>();
        var voiceReasons = new List<string>();

        for (int i = 0; i < recipe.Plan.Shots.Count; i++)
        {
            var shot = recipe.Plan.Shots[i];
            var voiceLine = recipe.Voice[i];

            var imgReq = new ImageRenderRequest(
                PromptSeed: shot.ImagePromptSeed,
                Prompt: shot.CaptionText,
                Width: 1920,
                Height: 1080,
                StyleTag: "indic-explainer-v1",
                Seed: recipe.MasterSeed);
            var imgRes = await images.RenderAsync(imgReq, ct).ConfigureAwait(false);
            imgBytes[i] = imgRes.PngBytes;
            imgReasons.Add(imgRes.Reason);

            var vReq = new VoiceRenderRequest(
                Text: voiceLine.Text,
                LanguageTag: voiceLine.LanguageTag,
                VoiceId: voiceLine.VoiceId,
                TargetDurationSeconds: voiceLine.TargetDurationSeconds,
                Seed: recipe.MasterSeed);
            var vRes = await voices.SynthesizeAsync(vReq, ct).ConfigureAwait(false);
            voiceBytes[i] = vRes.PcmBytes;
            voiceReasons.Add(vRes.Reason);
        }

        var manifest = BuildManifest(recipe, imgBytes, voiceBytes, workDir);
        var ff = await runner.RunAsync(manifest, ct).ConfigureAwait(false);

        return new SlideshowRenderOutcome(
            Manifest: manifest,
            Mp4ContentHashBlake2b: ff.Mp4ContentHashBlake2b,
            Success: ff.Success,
            ImageReasons: imgReasons,
            VoiceReasons: voiceReasons,
            Reason: $"{Ns} job={recipe.JobId} shots={recipe.Plan.Shots.Count} ok={ff.Success}");
    }
}

public sealed record SlideshowRenderOutcome(
    CompositorManifest Manifest,
    string Mp4ContentHashBlake2b,
    bool Success,
    IReadOnlyList<string> ImageReasons,
    IReadOnlyList<string> VoiceReasons,
    string Reason);
