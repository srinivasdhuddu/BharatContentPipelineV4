// Cinema OS Phase X · KAN-28 (Story 2) — Parallax2_5D dispatcher impl.
//
// Calls /api/layersplit/split/json (multipart: image + numLayers) and
// /api/parallax/compose (JSON: layers + camera + duration) through the
// API gateway. LayerSplit internally calls DepthService, so the
// dispatcher only needs two HTTP calls per shot. The composer streams
// back an mp4; we save it to {IntermediateDir}/{beatId}.silent.mp4
// and either rename it to OutputPath (no voice) or run ffmpeg to mux
// the voice WAV in (voice supplied). Both paths are atomic ({.tmp} →
// File.Move overwrite).
//
// Determinism: composer is seedless given the same inputs (its three.js
// + headless-gl pipeline + ffmpeg yuv420p H.264 encode is deterministic
// per input frame). Same keyframe + same camera + same duration ⇒
// byte-identical silent.mp4. ffmpeg mux with -c:v copy preserves the
// video bitstream verbatim, so final-mp4 SHA depends only on inputs.

using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Director;

namespace OrchestratorService.Services.FirstMovie;

public sealed class FirstMovieParallaxDispatcher : IFirstMovieParallaxDispatcher
{
    private readonly HttpClient _http;
    private readonly IFfmpegRunner _ffmpeg;
    private readonly ILogger<FirstMovieParallaxDispatcher> _log;

    private const int DefaultWidth     = 1920;
    private const int DefaultHeight    = 1080;
    private const int DefaultFps       = 30;
    private const int DefaultNumLayers = 3;

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public FirstMovieParallaxDispatcher(
        HttpClient http,
        IFfmpegRunner ffmpeg,
        ILogger<FirstMovieParallaxDispatcher> log)
    {
        _http   = http;
        _ffmpeg = ffmpeg;
        _log    = log;
    }

    public async Task DispatchAsync(ParallaxShotRequest request, CancellationToken ct)
    {
        if (request is null) throw new ArgumentNullException(nameof(request));
        if (string.IsNullOrWhiteSpace(request.KeyframePath))
            throw new ArgumentException("KeyframePath is required.", nameof(request));
        if (!File.Exists(request.KeyframePath))
            throw new FileNotFoundException("Parallax dispatcher cannot find keyframe.", request.KeyframePath);
        if (request.DurationSec <= 0)
            throw new ArgumentException("DurationSec must be > 0.", nameof(request));
        if (request.Engine != ShotEngine.Parallax2_5D && request.Engine != ShotEngine.Slideshow)
            throw new ArgumentException(
                $"Parallax dispatcher only handles Parallax2_5D and Slideshow; got {request.Engine}.", nameof(request));

        Directory.CreateDirectory(request.IntermediateDir);
        Directory.CreateDirectory(Path.GetDirectoryName(request.OutputPath)!);

        // ── Step 1 — Layer extraction ────────────────────────────
        // Single-plane mode (Tier A polish) bypasses LayerSplit: it loads
        // the keyframe PNG directly and synthesises one full-cover layer.
        // This eliminates the alpha-cutout halos that appear around FG
        // figures when LayerSplit-derived mattes move at parallax rates.
        IReadOnlyList<LayerEntry> layers;
        if (request.UseSinglePlane)
        {
            var pngBytes = await File.ReadAllBytesAsync(request.KeyframePath, ct).ConfigureAwait(false);
            layers = new[]
            {
                new LayerEntry(
                    Index:          0,
                    ParallaxFactor: 1.0,
                    PngBase64:      Convert.ToBase64String(pngBytes))
            };
            _log.LogInformation("KAN-28 parallax dispatch beat={Beat} engine={Engine} mode=single-plane duration={Dur}s",
                request.BeatId, request.Engine, request.DurationSec);
        }
        else
        {
            layers = await CallLayerSplitAsync(request.KeyframePath, ct).ConfigureAwait(false);
            if (layers.Count == 0)
                throw new InvalidOperationException(
                    $"LayerSplit returned 0 layers for beat {request.BeatId} — cannot compose parallax.");

            _log.LogInformation("KAN-28 parallax dispatch beat={Beat} engine={Engine} layers={Layers} duration={Dur}s",
                request.BeatId, request.Engine, layers.Count, request.DurationSec);
        }

        // ── Step 2 — Compose silent mp4 ───────────────────────────────────
        var silentMp4 = Path.Combine(request.IntermediateDir, $"{request.BeatId}.silent.mp4");
        var (camKind, camAmount) = MapCamera(request.Camera, request.Engine);
        await CallComposerAsync(layers, request.DurationSec, camKind, camAmount, silentMp4, ct)
            .ConfigureAwait(false);

        // ── Step 3 — Audio mux (if voice supplied) ────────────────────────
        if (!string.IsNullOrEmpty(request.VoicePath) && File.Exists(request.VoicePath))
        {
            await MuxAudioAsync(silentMp4, request.VoicePath, request.DurationSec, request.OutputPath, ct)
                .ConfigureAwait(false);
        }
        else
        {
            // No voice for this shot — silent composer output IS the final.
            // Atomic move to the requested OutputPath.
            var tmp = request.OutputPath + ".tmp";
            File.Copy(silentMp4, tmp, overwrite: true);
            File.Move(tmp, request.OutputPath, overwrite: true);
        }

        if (!File.Exists(request.OutputPath))
            throw new InvalidOperationException(
                $"Parallax dispatcher reported success for beat {request.BeatId} but {request.OutputPath} is missing on disk.");
    }

    // ── pipeline calls ───────────────────────────────────────────────────

    private async Task<IReadOnlyList<LayerEntry>> CallLayerSplitAsync(string keyframePath, CancellationToken ct)
    {
        using var form = new MultipartFormDataContent();
        var pngBytes = await File.ReadAllBytesAsync(keyframePath, ct).ConfigureAwait(false);
        var imageContent = new ByteArrayContent(pngBytes);
        imageContent.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        form.Add(imageContent, "image", Path.GetFileName(keyframePath));
        form.Add(new StringContent(DefaultNumLayers.ToString()), "numLayers");

        using var resp = await _http.PostAsync("/api/layersplit/split/json", form, ct).ConfigureAwait(false);
        if (!resp.IsSuccessStatusCode)
        {
            var body = await SafeReadAsync(resp, ct).ConfigureAwait(false);
            throw new InvalidOperationException(
                $"LayerSplit call failed with HTTP {(int)resp.StatusCode}: {body}");
        }
        var env = await resp.Content.ReadFromJsonAsync<LayerSplitEnvelope>(JsonOpts, ct).ConfigureAwait(false)
                  ?? throw new InvalidOperationException("LayerSplit returned a null envelope.");
        return env.Layers ?? Array.Empty<LayerEntry>();
    }

    private async Task CallComposerAsync(
        IReadOnlyList<LayerEntry> layers,
        double durationSec,
        string cameraKind,
        double cameraAmount,
        string outputMp4Path,
        CancellationToken ct)
    {
        var body = new
        {
            width       = DefaultWidth,
            height      = DefaultHeight,
            fps         = DefaultFps,
            durationSec,
            camera      = new { kind = cameraKind, amount = cameraAmount },
            layers      = layers.Select(l => new { l.Index, l.ParallaxFactor, l.PngBase64 })
        };
        using var resp = await _http.PostAsJsonAsync("/api/parallax/compose", body, JsonOpts, ct).ConfigureAwait(false);
        if (!resp.IsSuccessStatusCode)
        {
            var detail = await SafeReadAsync(resp, ct).ConfigureAwait(false);
            throw new InvalidOperationException(
                $"ParallaxComposer call failed with HTTP {(int)resp.StatusCode}: {detail}");
        }
        // Atomic write of the silent mp4.
        var tmp = outputMp4Path + ".tmp";
        await using (var inStream = await resp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false))
        await using (var outStream = File.Create(tmp))
        {
            await inStream.CopyToAsync(outStream, ct).ConfigureAwait(false);
        }
        File.Move(tmp, outputMp4Path, overwrite: true);
    }

    private async Task MuxAudioAsync(
        string silentMp4,
        string voiceWav,
        double durationSec,
        string outputPath,
        CancellationToken ct)
    {
        var tmp = outputPath + ".tmp";
        // Deterministic mux: copy video bitstream verbatim, encode voice to AAC
        // 192 kbps / 48 kHz, clamp to shot duration. -y overwrites tmp.
        var args = new[]
        {
            "-y",
            "-i", silentMp4,
            "-i", voiceWav,
            "-c:v", "copy",
            "-c:a", "aac",
            "-b:a", "192k",
            "-ar", "48000",
            "-map", "0:v:0",
            "-map", "1:a:0",
            "-t", durationSec.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture),
            "-f", "mp4",
            tmp
        };
        await _ffmpeg.RunAsync(args, ct).ConfigureAwait(false);
        if (!File.Exists(tmp))
            throw new InvalidOperationException(
                $"ffmpeg mux reported success but {tmp} is missing on disk.");
        File.Move(tmp, outputPath, overwrite: true);
    }

    // ── camera mapping ───────────────────────────────────────────────────

    /// <summary>
    /// Maps the cinematic <see cref="CameraMove"/> enum onto the composer's
    /// supported camera kinds (pushIn / pullOut / panLeft / panRight).
    /// 3D-only moves (Orbit, Crane) degrade honestly to the closest 2.5D
    /// move and document the substitution. Slideshow flattens to a static
    /// pushIn with amount=0.0 (no movement).
    /// </summary>
    /// <remarks>Public for testability — no behavioural API surface impact.</remarks>
    public static (string kind, double amount) MapCamera(CameraMove move, ShotEngine engine)
    {
        if (engine == ShotEngine.Slideshow) return ("pushIn", 0.0);
        return move switch
        {
            CameraMove.Static     => ("pushIn", 0.05),  // tiny push to avoid a frozen frame
            CameraMove.PushIn     => ("pushIn", 0.40),
            CameraMove.PullOut    => ("pullOut", 0.40),
            CameraMove.PanLeft    => ("panLeft", 0.40),
            CameraMove.PanRight   => ("panRight", 0.40),
            CameraMove.OrbitLeft  => ("panLeft", 0.60),  // honest degrade — 2.5D has no orbit
            CameraMove.OrbitRight => ("panRight", 0.60), // honest degrade
            CameraMove.Crane      => ("pushIn", 0.50),   // honest degrade — 2.5D has no Y axis
            CameraMove.Handheld   => ("pushIn", 0.30),   // honest degrade — no jitter modelled
            _                     => ("pushIn", 0.40)
        };
    }

    // ── helpers + envelopes ──────────────────────────────────────────────

    private static async Task<string> SafeReadAsync(HttpResponseMessage resp, CancellationToken ct)
    {
        try { return await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false); }
        catch { return "(no body)"; }
    }

    /// <summary>JSON envelope returned by /api/layersplit/split/json.</summary>
    private sealed record LayerSplitEnvelope(
        [property: JsonPropertyName("numLayers")] int NumLayers,
        [property: JsonPropertyName("layers")]    IReadOnlyList<LayerEntry>? Layers);

    /// <summary>One depth-quantized RGBA layer from LayerSplit.</summary>
    public sealed record LayerEntry(
        [property: JsonPropertyName("index")]          int Index,
        [property: JsonPropertyName("parallaxFactor")] double ParallaxFactor,
        [property: JsonPropertyName("pngBase64")]      string PngBase64,
        [property: JsonPropertyName("width")]          int? Width = null,
        [property: JsonPropertyName("height")]         int? Height = null);
}
