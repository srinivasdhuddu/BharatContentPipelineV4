// Tier-C · Phase C3 — EEVEE-Next-via-xvfb dispatcher impl.
//
// Pipeline:
//   1. Resolve absolute character + hdri paths (validated up-front).
//   2. POST {sourceJobId, characterBlendPaths[], hdriEnvPath, output, …}
//      to BlenderWorker /api/blender/render/eevee-xvfb. The worker shells
//      `xvfb-run -a blender -b -E BLENDER_EEVEE_NEXT … -a`.
//   3. Copy the rendered silent mp4 to a stable local intermediate path.
//   4. Mux real WAV (if VoicePath is supplied + exists) OR a silent AAC
//      track into the OutputPath atomically. Tier-C concat needs every
//      shot to carry an audio track.
//
// Reason-trace: Ns = "tierc.eevee.dispatch" echoed in every error string.
//
// Honest scope:
//   * No render-engine fallback. If the worker reports EGL contamination
//     or xvfb absence we surface the error and fail. Charter rule #12.
//   * No EnvironmentFactory call here — Tier-C uses the asset-ledger-staged
//     HDRI directly, picked by the caller from
//     docs/TIER_C_ASSET_LEDGER.md.
//   * Sealed behind a feature flag at FirstMovieRenderer; this class lands
//     in C3 with a smoke-only unit gate. Real-Blender E2E is C7's gate.

using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using SharedLibrary.Director;
using SharedLibrary.Intelligence.Assets.V2.Librarian;

namespace OrchestratorService.Services.FirstMovie;

public sealed class FirstMovieEeveeXvfbDispatcher(
    HttpClient http,
    IFfmpegRunner ffmpeg,
    ILogger<FirstMovieEeveeXvfbDispatcher> log,
    IGlobalLibrarian? librarian = null) : IFirstMovieEeveeXvfbDispatcher
{
    private const string Ns = "tierc.eevee.dispatch";
    // ALS2-1 — reason-trace namespace for librarian-routed asset resolution.
    // Currently only exposed via LastResolutionTrace; in-dispatcher call-site
    // replacement deferred (request record needs an AssetSpecs field which is
    // a downstream schema change — tracked as ALS2-1 follow-up).
    private const string DispatchNs = "asset.dispatch.eevee";

    // ALS2-1 — optional librarian.  Null = legacy hand-staged paths.
    private readonly IGlobalLibrarian? _librarian = librarian;

    /// <summary>
    /// ALS2-1 — the most recent <see cref="ResolutionTrace"/> set by a
    /// librarian-routed dispatch (currently only via the public
    /// <see cref="ResolveSpecsForDispatch"/> seam).  Null when legacy.
    /// Manifest writers consume this to embed <c>assetResolutionTrace[]</c>.
    /// </summary>
    public ResolutionTrace? LastResolutionTrace { get; private set; }

    /// <summary>
    /// ALS2-1 seam — callers (or wrapping renderers) that already have
    /// <see cref="SharedLibrary.Intelligence.Assets.V2.Search.AssetSearchSpec"/>s
    /// can resolve through the librarian without invoking the full
    /// <see cref="DispatchAsync"/> network path.  The returned trace is
    /// also captured into <see cref="LastResolutionTrace"/>.  Throws
    /// <see cref="AssetResolutionRefusedException"/> on AllOk=false.
    /// </summary>
    public ResolutionTrace ResolveSpecsForDispatch(
        System.Collections.Immutable.ImmutableArray<
            SharedLibrary.Intelligence.Assets.V2.Search.AssetSearchSpec> specs,
        string? beatId = null)
    {
        if (_librarian is null)
            throw new InvalidOperationException(
                $"[{DispatchNs}.no-librarian] dispatcher was constructed without an IGlobalLibrarian; " +
                "librarian-routed resolution unavailable until ALS2-2 wires production stores.");
        var trace = DispatcherAssetResolver.Resolve(DispatchEngine.Eevee, _librarian, specs, beatId);
        LastResolutionTrace = trace;
        return trace;
    }

    private const int    DefaultWidth     = 1920;
    private const int    DefaultHeight    = 1080;
    private const int    DefaultFps       = 24;
    // Worker writes silent mp4s here on the shared bharat_media volume so
    // both orchestrator and bharat_blender containers see the file.
    private const string SharedMediaEeveeDir = "/app/media/firstmovie/eevee_xvfb";

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public async Task DispatchAsync(EeveeXvfbShotRequest request, CancellationToken ct)
    {
        if (request is null) throw new ArgumentNullException(nameof(request));

        // ── Validation (reason-traced) ────────────────────────────────────
        if (request.Engine != ShotEngine.Eevee3D)
            throw new ArgumentException(
                $"[{Ns}.engine] dispatcher only handles Eevee3D; got {request.Engine}.", nameof(request));
        if (request.CharacterBlendPaths is null || request.CharacterBlendPaths.Count == 0)
            throw new ArgumentException(
                $"[{Ns}.characters] beat {request.BeatId} requires at least one character blend path.", nameof(request));
        for (var i = 0; i < request.CharacterBlendPaths.Count; i++)
        {
            var p = request.CharacterBlendPaths[i];
            if (string.IsNullOrWhiteSpace(p))
                throw new ArgumentException(
                    $"[{Ns}.characters] beat {request.BeatId} character[{i}] is empty.", nameof(request));
        }
        if (string.IsNullOrWhiteSpace(request.HdriEnvPath))
            throw new ArgumentException(
                $"[{Ns}.hdri] beat {request.BeatId} requires HdriEnvPath (Tier-C ledger-staged); none was set.", nameof(request));
        if (request.DurationSec <= 0)
            throw new ArgumentException(
                $"[{Ns}.duration] beat {request.BeatId} DurationSec must be > 0.", nameof(request));

        Directory.CreateDirectory(request.IntermediateDir);
        Directory.CreateDirectory(Path.GetDirectoryName(request.OutputPath)!);

        // ── Step 1 — Pick a shared path the Blender container can write ──
        var sharedSilentMp4 = Path.Combine(SharedMediaEeveeDir, $"{request.BeatId}.silent.mp4")
            .Replace('\\', '/');

        log.LogInformation(
            "[{Ns}.spawn] beat={Beat} chars={NChars} hdri={Hdri} duration={Dur}s out={Out}",
            Ns, request.BeatId, request.CharacterBlendPaths.Count, request.HdriEnvPath,
            request.DurationSec, sharedSilentMp4);

        // ── Step 2 — Worker call (synchronous; xvfb-run wraps blender) ───
        var composeReq = new EeveeXvfbRenderRequest(
            SourceJobId:          request.BeatId,
            CharacterBlendPaths:  request.CharacterBlendPaths,
            HdriEnvPath:          request.HdriEnvPath,
            OutputMp4Path:        sharedSilentMp4,
            DurationSec:          request.DurationSec,
            Fps:                  DefaultFps,
            WidthPx:              DefaultWidth,
            HeightPx:             DefaultHeight,
            Lighting:             string.IsNullOrWhiteSpace(request.Lighting) ? null : request.Lighting,
            LensMm:               LensMm(request.Lens),
            CameraPreset:         CameraPreset(request.Camera),
            Engine:               "BLENDER_EEVEE_NEXT");

        var composeResp = await CallWorkerAsync(composeReq, ct).ConfigureAwait(false);
        if (!composeResp.Success || string.IsNullOrEmpty(composeResp.OutputMp4Path))
            throw new InvalidOperationException(
                $"[{Ns}.worker] worker reported success=false for beat {request.BeatId}.");
        if (!File.Exists(composeResp.OutputMp4Path))
            throw new InvalidOperationException(
                $"[{Ns}.worker] worker reported success for beat {request.BeatId} but {composeResp.OutputMp4Path} is missing on disk.");

        // ── Step 3 — Stage local copy + mux ──────────────────────────────
        var localSilentMp4 = Path.Combine(request.IntermediateDir, $"{request.BeatId}.silent.mp4");
        File.Copy(composeResp.OutputMp4Path, localSilentMp4, overwrite: true);

        if (!string.IsNullOrEmpty(request.VoicePath) && File.Exists(request.VoicePath))
        {
            await MuxAudioAsync(localSilentMp4, request.VoicePath!, request.DurationSec, request.OutputPath, ct)
                .ConfigureAwait(false);
        }
        else
        {
            await MuxSilentAudioAsync(localSilentMp4, request.DurationSec, request.OutputPath, ct)
                .ConfigureAwait(false);
        }

        if (!File.Exists(request.OutputPath))
            throw new InvalidOperationException(
                $"[{Ns}.output] reported success for beat {request.BeatId} but {request.OutputPath} is missing on disk.");
    }

    // ── pipeline calls ───────────────────────────────────────────────────

    private async Task<EeveeXvfbRenderResponse> CallWorkerAsync(EeveeXvfbRenderRequest req, CancellationToken ct)
    {
        // Long-running synchronous render; HttpClient timeout is set wide
        // at DI registration (matches Cinematic3D dispatcher's 30-min cap).
        using var resp = await http.PostAsJsonAsync("/api/blender/render/eevee-xvfb", req, JsonOpts, ct)
            .ConfigureAwait(false);
        if (!resp.IsSuccessStatusCode)
        {
            var detail = await SafeReadAsync(resp, ct).ConfigureAwait(false);
            throw new InvalidOperationException(
                $"[{Ns}.worker] BlenderWorker xvfb-render failed with HTTP {(int)resp.StatusCode}: {detail}");
        }
        var env = await resp.Content.ReadFromJsonAsync<EeveeXvfbRenderResponse>(JsonOpts, ct).ConfigureAwait(false);
        if (env is null) throw new InvalidOperationException($"[{Ns}.worker] xvfb-render returned null payload.");
        return env;
    }

    private async Task MuxAudioAsync(
        string silentMp4, string voiceWav, double durationSec, string outputPath, CancellationToken ct)
    {
        var tmp = outputPath + ".tmp";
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
            "-t", durationSec.ToString("0.###", CultureInfo.InvariantCulture),
            "-f", "mp4",
            tmp
        };
        await ffmpeg.RunAsync(args, ct).ConfigureAwait(false);
        if (!File.Exists(tmp))
            throw new InvalidOperationException(
                $"[{Ns}.mux] ffmpeg mux reported success but {tmp} is missing on disk.");
        File.Move(tmp, outputPath, overwrite: true);
    }

    private async Task MuxSilentAudioAsync(
        string silentMp4, double durationSec, string outputPath, CancellationToken ct)
    {
        var tmp = outputPath + ".tmp";
        var args = new[]
        {
            "-y",
            "-i", silentMp4,
            "-f", "lavfi",
            "-i", "anullsrc=channel_layout=mono:sample_rate=48000",
            "-c:v", "copy",
            "-c:a", "aac",
            "-b:a", "192k",
            "-ar", "48000",
            "-shortest",
            "-map", "0:v:0",
            "-map", "1:a:0",
            "-t", durationSec.ToString("0.###", CultureInfo.InvariantCulture),
            "-f", "mp4",
            tmp
        };
        await ffmpeg.RunAsync(args, ct).ConfigureAwait(false);
        if (!File.Exists(tmp))
            throw new InvalidOperationException(
                $"[{Ns}.mux] silent-audio mux reported success but {tmp} is missing on disk.");
        File.Move(tmp, outputPath, overwrite: true);
    }

    // ── presets (mirror FirstMovieCinematic3DDispatcher for parity) ─────

    public static string CameraPreset(CameraMove camera) => camera switch
    {
        CameraMove.Static     => "establishing",
        CameraMove.PushIn     => "medium",
        CameraMove.PullOut    => "establishing",
        CameraMove.PanLeft    => "medium",
        CameraMove.PanRight   => "medium",
        CameraMove.OrbitLeft  => "over-shoulder",
        CameraMove.OrbitRight => "over-shoulder",
        CameraMove.Crane      => "low-angle",
        CameraMove.Handheld   => "close-up",
        _                      => "default"
    };

    public static double LensMm(Lens lens) => lens switch
    {
        Lens.Wide24mm     => 24.0,
        Lens.Standard35mm => 35.0,
        Lens.Portrait50mm => 50.0,
        Lens.Tele85mm     => 85.0,
        Lens.Tele135mm    => 135.0,
        _                  => 50.0
    };

    private static async Task<string> SafeReadAsync(HttpResponseMessage resp, CancellationToken ct)
    {
        try { return await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false); }
        catch { return "(no body)"; }
    }

    /// <summary>Tier-C C3 — request body sent to BlenderWorker /render/eevee-xvfb.</summary>
    private sealed record EeveeXvfbRenderRequest(
        [property: JsonPropertyName("sourceJobId")]         string SourceJobId,
        [property: JsonPropertyName("characterBlendPaths")] IReadOnlyList<string> CharacterBlendPaths,
        [property: JsonPropertyName("hdriEnvPath")]         string HdriEnvPath,
        [property: JsonPropertyName("outputMp4Path")]       string OutputMp4Path,
        [property: JsonPropertyName("durationSec")]         double DurationSec,
        [property: JsonPropertyName("fps")]                 int Fps,
        [property: JsonPropertyName("widthPx")]             int WidthPx,
        [property: JsonPropertyName("heightPx")]            int HeightPx,
        [property: JsonPropertyName("lighting")]            string? Lighting,
        [property: JsonPropertyName("lensMm")]              double LensMm,
        [property: JsonPropertyName("cameraPreset")]        string? CameraPreset,
        [property: JsonPropertyName("engine")]              string Engine);

    /// <summary>Tier-C C3 — response from BlenderWorker /render/eevee-xvfb.</summary>
    private sealed record EeveeXvfbRenderResponse(
        [property: JsonPropertyName("success")]       bool Success,
        [property: JsonPropertyName("outputMp4Path")] string OutputMp4Path,
        [property: JsonPropertyName("durationSec")]   double DurationSec,
        [property: JsonPropertyName("costUsd")]       double CostUsd,
        [property: JsonPropertyName("engineId")]      string? EngineId);
}
