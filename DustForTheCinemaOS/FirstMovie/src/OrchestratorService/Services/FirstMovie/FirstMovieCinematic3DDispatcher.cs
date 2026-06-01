// Cinema OS Phase X · KAN-27 (Story 3) — Cinematic3D dispatcher impl.
//
// Pipeline (KAN-34 honest cinematic path):
//   1. POST /api/env/build {envId} → {templateBlendPath, thumbnailPath}.
//   2. For each characterId in request.Characters → resolve a pre-rigged
//      blend path under FirstMovieOptions.RiggingAssetsRoot. Operator
//      pre-stages these via /rig/auto-rig (no per-shot rigging cost).
//   3. POST /api/blender/render/cinematic on the BlenderWorker HTTP composer
//      (synchronous): hands {envBlendPath, characterBlendPaths[], camera,
//      lens, lighting, duration, output} → Blender headless writes a real
//      EEVEE-rendered mp4 to a path on the shared bharat_media volume.
//   4. Copy the rendered mp4 (response.outputMp4Path) → request.OutputPath
//      atomically. If VoicePath is supplied, mux the WAV via IFfmpegRunner
//      (-c:v copy -c:a aac → byte-identical video on rerun).
//
// Why not /api/render/render anymore: that endpoint is the legacy
// CinematicRenderService which is ffmpeg-only and physically cannot consume
// .blend files. KAN-34 wires us directly to BlenderWorker which has bpy +
// the Blender 4.2 binary inside the container.

using System.Collections.Immutable;
using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using SharedLibrary.Director;
using SharedLibrary.Intelligence.Assets.V2;
using SharedLibrary.Intelligence.Assets.V2.Librarian;
using SharedLibrary.Intelligence.Assets.V2.Search;
using SharedLibrary.Models.World;

namespace OrchestratorService.Services.FirstMovie;

public sealed class FirstMovieCinematic3DDispatcher : IFirstMovieCinematic3DDispatcher
{
    // ALS2-1 — reason-trace namespace for librarian-routed asset resolution.
    private const string DispatchNs = "asset.dispatch.cycles";

    private readonly HttpClient _http;
    private readonly IFfmpegRunner _ffmpeg;
    private readonly FirstMovieOptions _opts;
    private readonly ILogger<FirstMovieCinematic3DDispatcher> _log;
    // ALS2-1 — optional librarian; null until ALS2-2 wires production EF stores.
    // When null, dispatcher behavior is byte-identical to pre-ALS2-1.
    private readonly IGlobalLibrarian? _librarian;

    /// <summary>
    /// ALS2-1 — the most recent <see cref="ResolutionTrace"/> produced by
    /// <see cref="DispatcherAssetResolver.Resolve"/> during a librarian-
    /// routed dispatch.  Null when the legacy hand-staged path was used.
    /// Manifest writers consume this to embed <c>assetResolutionTrace[]</c>.
    /// </summary>
    public ResolutionTrace? LastResolutionTrace { get; private set; }

    private const int    DefaultWidth     = 1920;
    private const int    DefaultHeight    = 1080;
    private const int    DefaultFps       = 24;
    // KAN-34 — Output path inside the shared bharat_media volume so both
    // the orchestrator and bharat_blender containers can see the file.
    // Both containers mount bharat_media at /app/media.
    private const string SharedMediaCinematicDir = "/app/media/firstmovie/cinematic3d";

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public FirstMovieCinematic3DDispatcher(
        HttpClient http,
        IFfmpegRunner ffmpeg,
        IOptions<FirstMovieOptions> opts,
        ILogger<FirstMovieCinematic3DDispatcher> log,
        IGlobalLibrarian? librarian = null)
    {
        _http      = http;
        _ffmpeg    = ffmpeg;
        _opts      = opts.Value;
        _log       = log;
        _librarian = librarian;
    }

    public async Task DispatchAsync(Cinematic3DShotRequest request, CancellationToken ct)
    {
        if (request is null) throw new ArgumentNullException(nameof(request));
        if (request.Engine != ShotEngine.Cinematic3D)
            throw new ArgumentException(
                $"Cinematic3D dispatcher only handles Cinematic3D; got {request.Engine}.", nameof(request));
        if (string.IsNullOrWhiteSpace(request.EnvironmentId))
            throw new ArgumentException(
                $"Cinematic3D shot {request.BeatId} requires an EnvironmentId — none was set.", nameof(request));
        if (request.Characters is null || request.Characters.Count == 0)
            throw new ArgumentException(
                $"Cinematic3D shot {request.BeatId} requires at least one character.", nameof(request));
        if (request.DurationSec <= 0)
            throw new ArgumentException("DurationSec must be > 0.", nameof(request));

        Directory.CreateDirectory(request.IntermediateDir);
        Directory.CreateDirectory(Path.GetDirectoryName(request.OutputPath)!);

        // ── Step 1 — Environment build ────────────────────────────────────
        var env = await CallEnvironmentBuildAsync(request.EnvironmentId!, ct).ConfigureAwait(false);

        // ── Step 2 — Resolve pre-rigged character paths ───────────────────
        // ALS2-1: when both a librarian and an AssetBcp47 are supplied,
        // route through the librarian seam.  Otherwise fall back to the
        // legacy hand-staged path lookup (byte-identical to pre-ALS2-1).
        // No silent fallback the OTHER way — if librarian-routing returns
        // not-AllOk, DispatcherAssetResolver.Resolve throws and we fail
        // the render with the trace recorded for manifest emission.
        IReadOnlyList<string> characterBlendPaths;
        if (_librarian is not null && !string.IsNullOrWhiteSpace(request.AssetBcp47))
        {
            characterBlendPaths = ResolveCharacterBlendPathsViaLibrarian(request);
        }
        else
        {
            LastResolutionTrace = null;
            characterBlendPaths = ResolveCharacterBlendPaths(request.BeatId, request.Characters);
        }

        // ── Step 3 — Pick a path the Blender container can write to ──────
        // Both containers share bharat_media at /app/media, so we always
        // write the silent cinematic mp4 there (regardless of where the
        // orchestrator's intermediate dir lives).
        var sharedSilentMp4 = Path.Combine(SharedMediaCinematicDir, $"{request.BeatId}.silent.mp4")
            .Replace('\\', '/');

        _log.LogInformation(
            "KAN-34 cinematic3D dispatch beat={Beat} env={EnvId} envBlend={EnvBlend} chars=[{Chars}] duration={Dur}s out={Out}",
            request.BeatId, request.EnvironmentId, env.TemplateBlendPath,
            string.Join(",", request.Characters), request.DurationSec, sharedSilentMp4);

        // ── Step 4 — Blender HTTP composer (synchronous) ─────────────────
        var composeReq = new BlenderComposeRequest(
            SourceJobId:          request.BeatId,
            EnvBlendPath:         env.TemplateBlendPath,
            CharacterBlendPaths:  characterBlendPaths,
            OutputMp4Path:        sharedSilentMp4,
            DurationSec:          request.DurationSec,
            Fps:                  DefaultFps,
            WidthPx:              DefaultWidth,
            HeightPx:             DefaultHeight,
            Lighting:             string.IsNullOrWhiteSpace(request.Lighting) ? null : request.Lighting,
            LensMm:               LensMm(request.Lens),
            CameraPreset:         CameraPreset(request.Camera));

        var composeResp = await CallBlenderComposeAsync(composeReq, ct).ConfigureAwait(false);
        if (!composeResp.Success || string.IsNullOrEmpty(composeResp.OutputMp4Path))
            throw new InvalidOperationException(
                $"BlenderWorker compose returned success=false for beat {request.BeatId}.");
        if (!File.Exists(composeResp.OutputMp4Path))
            throw new InvalidOperationException(
                $"BlenderWorker reported success for beat {request.BeatId} but {composeResp.OutputMp4Path} is missing on disk.");

        // ── Step 5 — Copy / mux to OutputPath ─────────────────────────────
        // Stage a local copy in the orchestrator's intermediate dir so the
        // ffmpeg mux step has a stable input path even if bharat_media gets
        // re-mounted between calls.
        var localSilentMp4 = Path.Combine(request.IntermediateDir, $"{request.BeatId}.silent.mp4");
        File.Copy(composeResp.OutputMp4Path, localSilentMp4, overwrite: true);

        if (!string.IsNullOrEmpty(request.VoicePath) && File.Exists(request.VoicePath))
        {
            await MuxAudioAsync(localSilentMp4, request.VoicePath!, request.DurationSec, request.OutputPath, ct)
                .ConfigureAwait(false);
        }
        else
        {
            // KAN-34: even when there is no voice for this beat we MUST emit
            // an AAC audio track so FirstMovieShotConcat's xfade/acrossfade
            // graph has a stream to consume. Silent shots without an audio
            // stream cause `[ai:a] matches no streams` at concat time.
            await MuxSilentAudioAsync(localSilentMp4, request.DurationSec, request.OutputPath, ct)
                .ConfigureAwait(false);
        }

        if (!File.Exists(request.OutputPath))
            throw new InvalidOperationException(
                $"Cinematic3D dispatcher reported success for beat {request.BeatId} but {request.OutputPath} is missing on disk.");
    }

    // ── pipeline calls ───────────────────────────────────────────────────

    private async Task<EnvBuildResponse> CallEnvironmentBuildAsync(string envId, CancellationToken ct)
    {
        var body = new { envId };
        using var resp = await _http.PostAsJsonAsync("/api/env/build", body, JsonOpts, ct).ConfigureAwait(false);
        if (!resp.IsSuccessStatusCode)
        {
            var detail = await SafeReadAsync(resp, ct).ConfigureAwait(false);
            throw new InvalidOperationException(
                $"EnvironmentFactory call failed with HTTP {(int)resp.StatusCode}: {detail}");
        }
        var env = await resp.Content.ReadFromJsonAsync<EnvBuildResponse>(JsonOpts, ct).ConfigureAwait(false);
        if (env is null || string.IsNullOrEmpty(env.TemplateBlendPath))
            throw new InvalidOperationException(
                $"EnvironmentFactory returned an empty payload for envId='{envId}'.");
        return env;
    }

    private IReadOnlyList<string> ResolveCharacterBlendPaths(string beatId, IReadOnlyList<string> characters)
    {
        var resolved = new List<string>(characters.Count);
        foreach (var characterId in characters)
        {
            if (string.IsNullOrWhiteSpace(characterId))
                throw new ArgumentException(
                    $"Cinematic3D shot {beatId} has an empty character id.", nameof(characters));
            var path = Path.Combine(_opts.RiggingAssetsRoot, $"{characterId}.rigged.blend");
            if (!File.Exists(path))
                throw new FileNotFoundException(
                    $"Cinematic3D dispatcher cannot find rigged blend for character '{characterId}' " +
                    $"at {path}. Operator must pre-stage via /rig/auto-rig (KAN-27 handoff).", path);
            resolved.Add(path);
        }
        return resolved;
    }

    /// <summary>
    /// ALS2-1 — librarian-routed character resolution.  Builds an
    /// <see cref="AssetSearchSpec"/> per character id, calls
    /// <see cref="DispatcherAssetResolver.Resolve"/> with engine=Cycles,
    /// records the trace into <see cref="LastResolutionTrace"/>, and
    /// returns the resolved on-disk paths in input order.  Throws
    /// <see cref="AssetResolutionRefusedException"/> on any
    /// Blocked / FactoryRefused entry — caller MUST surface, never silent.
    /// </summary>
    private IReadOnlyList<string> ResolveCharacterBlendPathsViaLibrarian(Cinematic3DShotRequest request)
    {
        var bcp47 = request.AssetBcp47!;
        var hardBlocked = (request.AssetHardBlockedCues is { Count: > 0 } hb)
            ? hb.ToImmutableArray()
            : ImmutableArray<string>.Empty;

        var specsBuilder = ImmutableArray.CreateBuilder<AssetSearchSpec>(request.Characters.Count);
        foreach (var characterId in request.Characters)
        {
            if (string.IsNullOrWhiteSpace(characterId))
                throw new ArgumentException(
                    $"[{DispatchNs}] Cinematic3D shot {request.BeatId} has an empty character id.",
                    nameof(request));
            specsBuilder.Add(new AssetSearchSpec(
                Kind:            AssetKind3D.Rig,
                Bcp47:           bcp47,
                Name:            characterId,
                StyleHash:       null,
                RequiredCues:    ImmutableArray<string>.Empty,
                HardBlockedCues: hardBlocked));
        }

        var trace = DispatcherAssetResolver.Resolve(
            engine:    DispatchEngine.Cycles,
            librarian: _librarian!,
            specs:     specsBuilder.ToImmutable(),
            beatId:    request.BeatId);

        LastResolutionTrace = trace;

        _log.LogInformation(
            "[{Ns}] beat={Beat} resolved={Resolved} generated={Generated} via librarian.",
            DispatchNs, request.BeatId, trace.ResolvedCount, trace.GeneratedCount);

        return DispatcherAssetResolver.CandidatePaths(trace);
    }

    private async Task<BlenderComposeResponse> CallBlenderComposeAsync(BlenderComposeRequest req, CancellationToken ct)
    {
        // KAN-34 — Long-running synchronous render. The caller's HttpClient
        // Timeout MUST be >= the worst-case render time (set to 30 minutes
        // via DI registration). Ocelot route /api/blender carries the
        // matching server-side Timeout=1800.
        using var resp = await _http.PostAsJsonAsync("/api/blender/render/cinematic", req, JsonOpts, ct)
            .ConfigureAwait(false);
        if (!resp.IsSuccessStatusCode)
        {
            var detail = await SafeReadAsync(resp, ct).ConfigureAwait(false);
            throw new InvalidOperationException(
                $"BlenderWorker compose failed with HTTP {(int)resp.StatusCode}: {detail}");
        }
        var env = await resp.Content.ReadFromJsonAsync<BlenderComposeResponse>(JsonOpts, ct).ConfigureAwait(false);
        if (env is null) throw new InvalidOperationException("BlenderWorker compose returned null payload.");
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
            // KAN-34: tmp filename ends with `.mp4.tmp` which ffmpeg cannot
            // probe to a known muxer, so force mp4 output explicitly.
            "-f", "mp4",
            tmp
        };
        await _ffmpeg.RunAsync(args, ct).ConfigureAwait(false);
        if (!File.Exists(tmp))
            throw new InvalidOperationException(
                $"ffmpeg mux reported success but {tmp} is missing on disk.");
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
        await _ffmpeg.RunAsync(args, ct).ConfigureAwait(false);
        if (!File.Exists(tmp))
            throw new InvalidOperationException(
                $"ffmpeg silent-audio mux reported success but {tmp} is missing on disk.");
        File.Move(tmp, outputPath, overwrite: true);
    }

    // ── presets ───────────────────────────────────────────────────────────

    /// <summary>Camera-preset slug consumed by compose_cinematic_scene.py.</summary>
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

    /// <summary>Lens millimetre value mapped from the abstract Lens enum.</summary>
    public static double LensMm(Lens lens) => lens switch
    {
        Lens.Wide24mm     => 24.0,
        Lens.Standard35mm => 35.0,
        Lens.Portrait50mm => 50.0,
        Lens.Tele85mm     => 85.0,
        Lens.Tele135mm    => 135.0,
        _                  => 50.0
    };

    // ── helpers + envelopes ──────────────────────────────────────────────

    private static async Task<string> SafeReadAsync(HttpResponseMessage resp, CancellationToken ct)
    {
        try { return await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false); }
        catch { return "(no body)"; }
    }

    private sealed record EnvBuildResponse(
        [property: JsonPropertyName("envId")]             string EnvId,
        [property: JsonPropertyName("templateBlendPath")] string TemplateBlendPath,
        [property: JsonPropertyName("thumbnailPath")]     string? ThumbnailPath,
        [property: JsonPropertyName("durationSec")]       double DurationSec);

    /// <summary>KAN-34 — request body sent to BlenderWorker /render/cinematic.</summary>
    private sealed record BlenderComposeRequest(
        [property: JsonPropertyName("sourceJobId")]         string SourceJobId,
        [property: JsonPropertyName("envBlendPath")]        string EnvBlendPath,
        [property: JsonPropertyName("characterBlendPaths")] IReadOnlyList<string> CharacterBlendPaths,
        [property: JsonPropertyName("outputMp4Path")]       string OutputMp4Path,
        [property: JsonPropertyName("durationSec")]         double DurationSec,
        [property: JsonPropertyName("fps")]                 int Fps,
        [property: JsonPropertyName("widthPx")]             int WidthPx,
        [property: JsonPropertyName("heightPx")]            int HeightPx,
        [property: JsonPropertyName("lighting")]            string? Lighting,
        [property: JsonPropertyName("lensMm")]              double LensMm,
        [property: JsonPropertyName("cameraPreset")]        string? CameraPreset);

    /// <summary>KAN-34 — response from BlenderWorker /render/cinematic.</summary>
    private sealed record BlenderComposeResponse(
        [property: JsonPropertyName("success")]       bool Success,
        [property: JsonPropertyName("outputMp4Path")] string OutputMp4Path,
        [property: JsonPropertyName("durationSec")]   double DurationSec,
        [property: JsonPropertyName("costUsd")]       double CostUsd,
        [property: JsonPropertyName("engineId")]      string? EngineId);
}
