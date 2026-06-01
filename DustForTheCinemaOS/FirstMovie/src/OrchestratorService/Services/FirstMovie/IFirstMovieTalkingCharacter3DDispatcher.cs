// Cinema OS Phase X · KAN-30 (Story 4) — TalkingCharacter3D per-shot dispatcher.
//
// Per-shot pipeline for shots whose Engine == TalkingCharacter3D (rigged
// dialogue close-ups). Single-call seam: POST /api/lipsync/3d on the
// CinematicRender facade, which internally:
//   1. Calls LipSyncService /lipsync/visemes (Rhubarb) on the voice WAV.
//   2. Calls RiggingService viseme-applier on the rigged .blend with the
//      cue timeline (jaw-bone driver / Auto-Rig Pro).
//   3. Bakes the animated scene via Blender Eevee Next → mp4.
//   4. Runs A/V drift check on the mp4 against the source audio.
//   5. Server-side hard gate at 100 ms drift returns 422.
//
// Additional client-side soft gate at FirstMovieOptions.LipSyncDriftWarnMs
// (default 60 ms) marks the shot QC=warning in the manifest. We never
// silently degrade — drift > server gate surfaces as InvalidOperationException.
//
// Honest dependencies:
//   • Voice path required (TC3D is dialogue-only).
//   • Single CharacterId required (TC3D is close-up dialogue, one speaker).
//   • Rigged blend pre-staged at {RiggingAssetsRoot}/{characterId}.rigged.blend.
//   • Any HTTP failure surfaces with stage + status code; no silent fallback
//     to Wav2Lip 2D or Parallax.

using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using SharedLibrary.Director;
using SharedLibrary.LipSync;

namespace OrchestratorService.Services.FirstMovie;

/// <summary>Per-shot TalkingCharacter3D request — drives the rigged-viseme path.</summary>
public sealed record TalkingCharacter3DShotRequest(
    string BeatId,
    string CharacterId,
    string VoicePath,
    double DurationSec,
    CameraMove Camera,
    Lens Lens,
    string Lighting,
    string OutputPath,
    string IntermediateDir,
    ShotEngine Engine);

/// <summary>Result of a TC3D dispatch — carries drift for QC propagation.</summary>
public sealed record TalkingCharacter3DShotResult(
    string OutputPath,
    double? DriftMs,
    string Qc);

public interface IFirstMovieTalkingCharacter3DDispatcher
{
    Task<TalkingCharacter3DShotResult> DispatchAsync(TalkingCharacter3DShotRequest request, CancellationToken ct);
}

public sealed class FirstMovieTalkingCharacter3DDispatcher : IFirstMovieTalkingCharacter3DDispatcher
{
    private readonly HttpClient _http;
    private readonly FirstMovieOptions _opts;
    private readonly ILogger<FirstMovieTalkingCharacter3DDispatcher> _log;

    public FirstMovieTalkingCharacter3DDispatcher(
        HttpClient http,
        IOptions<FirstMovieOptions> opts,
        ILogger<FirstMovieTalkingCharacter3DDispatcher> log)
    {
        _http = http;
        _opts = opts.Value;
        _log  = log;
    }

    public async Task<TalkingCharacter3DShotResult> DispatchAsync(TalkingCharacter3DShotRequest request, CancellationToken ct)
    {
        // ── validation ────────────────────────────────────────────────
        if (request.Engine != ShotEngine.TalkingCharacter3D)
            throw new ArgumentException(
                $"FirstMovieTalkingCharacter3DDispatcher only handles TalkingCharacter3D shots; got {request.Engine}.",
                nameof(request));
        if (string.IsNullOrWhiteSpace(request.CharacterId))
            throw new ArgumentException("CharacterId is required for TalkingCharacter3D shots.", nameof(request));
        if (string.IsNullOrWhiteSpace(request.VoicePath))
            throw new ArgumentException(
                "VoicePath is required for TalkingCharacter3D shots — the rigged-viseme path is dialogue-only.",
                nameof(request));
        if (!File.Exists(request.VoicePath))
            throw new FileNotFoundException(
                $"VoicePath '{request.VoicePath}' not found for beat {request.BeatId}.", request.VoicePath);
        if (request.DurationSec <= 0)
            throw new ArgumentException("DurationSec must be positive.", nameof(request));

        var rigPath = ResolveRiggedBlendPath(request.CharacterId);

        Directory.CreateDirectory(request.IntermediateDir);
        Directory.CreateDirectory(Path.GetDirectoryName(request.OutputPath)!);

        // ── single-call lipsync 3D facade ────────────────────────────
        var body = new LipSync3DRequest(
            CharacterId:        request.CharacterId,
            RigBlendPath:       rigPath,
            AudioPath:          request.VoicePath,
            RiggingServiceUrl:  _opts.RiggingServiceUrl,
            DialogText:         null,
            Render:             true,
            RenderFrames:       null);

        _log.LogInformation(
            "KAN-30 TC3D dispatch beat={Beat} char={Char} voice={Voice} rig={Rig}",
            request.BeatId, request.CharacterId, request.VoicePath, rigPath);

        HttpResponseMessage resp;
        try
        {
            resp = await _http.PostAsJsonAsync("/api/lipsync/3d", body, ct).ConfigureAwait(false);
        }
        catch (HttpRequestException ex)
        {
            throw new InvalidOperationException(
                $"LipSync3D facade unreachable for beat {request.BeatId}: {ex.Message}", ex);
        }

        if (!resp.IsSuccessStatusCode)
        {
            var detail = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            // Server gate is 100 ms drift → HTTP 422; surface verbatim, no fallback.
            throw new InvalidOperationException(
                $"LipSync3D failed for beat {request.BeatId} (status {(int)resp.StatusCode}): {detail}");
        }

        var payload = await resp.Content.ReadFromJsonAsync<LipSync3DResponse>(cancellationToken: ct).ConfigureAwait(false)
            ?? throw new InvalidOperationException(
                $"LipSync3D for beat {request.BeatId} returned an empty body.");

        if (string.IsNullOrWhiteSpace(payload.Mp4Path))
            throw new InvalidOperationException(
                $"LipSync3D for beat {request.BeatId} did not return an Mp4Path — Render=true was requested.");
        if (!File.Exists(payload.Mp4Path))
            throw new InvalidOperationException(
                $"LipSync3D for beat {request.BeatId} reported Mp4Path '{payload.Mp4Path}' but the file is missing on disk.");

        // ── soft drift gate (server gate is 100 ms, ours is opts.LipSyncDriftWarnMs). ──
        var qc = "ok";
        if (payload.DriftMs is double drift && drift > _opts.LipSyncDriftWarnMs)
        {
            qc = "warning";
            _log.LogWarning(
                "KAN-30 TC3D beat={Beat} drift={DriftMs:F1} ms > warn threshold {Warn:F1} ms — manifest QC=warning.",
                request.BeatId, drift, _opts.LipSyncDriftWarnMs);
        }

        // ── atomic copy to per-shot output (lipsync mp4 already has audio muxed). ──
        var tmp = request.OutputPath + ".tmp";
        if (File.Exists(tmp)) File.Delete(tmp);
        File.Copy(payload.Mp4Path, tmp, overwrite: true);
        if (File.Exists(request.OutputPath)) File.Delete(request.OutputPath);
        File.Move(tmp, request.OutputPath);

        return new TalkingCharacter3DShotResult(
            OutputPath: request.OutputPath,
            DriftMs:    payload.DriftMs,
            Qc:         qc);
    }

    private string ResolveRiggedBlendPath(string characterId)
    {
        var path = Path.Combine(_opts.RiggingAssetsRoot, $"{characterId}.rigged.blend");
        if (!File.Exists(path))
            throw new FileNotFoundException(
                $"Pre-rigged blend for character '{characterId}' not found at '{path}'. "
                + "KAN-30 handoff: stage rigged blends via RiggingService /rig/auto-rig before runtime.",
                path);
        return path;
    }
}
