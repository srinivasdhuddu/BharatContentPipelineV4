// Cinema OS Phase X · KAN-28 (Story 2) — Parallax2_5D per-shot dispatcher.
//
// Drives a single shot end-to-end through the Depth → LayerSplit → Composer
// pipeline (already deployed as DepthService / LayerSplitService /
// ParallaxComposer sidecars) and produces one mp4 at OutputPath. If a
// VoicePath is supplied, the dispatcher muxes the WAV onto the silent
// composer output via IFfmpegRunner. If not, the silent composer mp4 is
// the final per-shot output (e.g. an "establishing" beat with no voice).
//
// Honest scope: Parallax2_5D and Slideshow engines route here. Slideshow
// is rendered with camera kind=pushIn amount=0.0 — composer produces a
// still-frame mp4. TalkingCharacter2D stays on the Wav2Lip path.
// TalkingCharacter3D + Cinematic3D keep failing honestly until KAN-30 / 27.

using SharedLibrary.Director;

namespace OrchestratorService.Services.FirstMovie;

/// <summary>
/// Per-shot input for the Parallax2_5D dispatcher.
/// </summary>
/// <param name="BeatId">Stable identifier — used for intermediate file names.</param>
/// <param name="KeyframePath">PNG keyframe (already produced by step 2 of the renderer).</param>
/// <param name="VoicePath">Optional WAV — if present, audio is muxed into the final mp4.</param>
/// <param name="DurationSec">Target shot duration. Composer renders exactly this long.</param>
/// <param name="Camera">CameraMove from the shot plan; mapped to composer camera kind.</param>
/// <param name="OutputPath">Final per-shot mp4 destination (atomically written).</param>
/// <param name="IntermediateDir">Directory for silent composer mp4s + temp work.</param>
/// <param name="Engine">
/// Either <see cref="ShotEngine.Parallax2_5D"/> or <see cref="ShotEngine.Slideshow"/>.
/// Slideshow is rendered with a flat (amount=0.0) camera move.
/// </param>
public sealed record ParallaxShotRequest(
    string BeatId,
    string KeyframePath,
    string? VoicePath,
    double DurationSec,
    CameraMove Camera,
    string OutputPath,
    string IntermediateDir,
    ShotEngine Engine,
    // FIVE-TIER EPIC (Tier A polish) — when true the dispatcher skips
    // LayerSplit and feeds the composer a single full-image plane built
    // straight from the keyframe PNG. Eliminates the FG/BG alpha-cutout
    // halos visible on image-animation reels. Default false preserves the
    // legacy multi-plane parallax behaviour bit-for-bit.
    bool UseSinglePlane = false);

public interface IFirstMovieParallaxDispatcher
{
    /// <summary>
    /// Runs Depth → LayerSplit → Composer (+ optional audio mux) and writes
    /// the per-shot mp4 atomically to <see cref="ParallaxShotRequest.OutputPath"/>.
    /// Throws on any underlying service failure — never silently degrades.
    /// </summary>
    Task DispatchAsync(ParallaxShotRequest request, CancellationToken ct);
}
