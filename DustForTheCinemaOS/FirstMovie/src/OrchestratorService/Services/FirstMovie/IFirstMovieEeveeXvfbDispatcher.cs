// Tier-C · Phase C3 — EEVEE-Next-via-xvfb dispatcher.
//
// Parallel to FirstMovieCinematic3DDispatcher, but:
//   * routes to a NEW BlenderWorker endpoint POST /api/blender/render/eevee-xvfb
//   * the worker shells `xvfb-run -a blender -b … -E BLENDER_EEVEE_NEXT … -a`
//   * the renderer hard-fails if $DISPLAY is set in the worker container
//     (anti-EGL guard, so we never silently fall back to the broken EGL path)
//   * caller supplies CHARACTER blend paths AND an HDRI environment path
//     directly (no EnvironmentFactory call) — Tier-C ledger-staged assets
//
// Reason-trace: every primitive echoes Ns = "tierc.eevee.dispatch"
//
// Sealed behind feature flag — FirstMovieRenderer does not route to this
// engine until Phase C5. C3 lands the dispatcher + worker entrypoint + the
// smoke-only unit gate.

using SharedLibrary.Director;

namespace OrchestratorService.Services.FirstMovie;

/// <summary>
/// Per-shot input for the EEVEE-Next-via-xvfb dispatcher.
/// </summary>
/// <param name="BeatId">Stable identifier — used for intermediate file names.</param>
/// <param name="CharacterBlendPaths">
/// Absolute paths to the pre-staged rigged character .blend files (resolved
/// from the Tier-C asset ledger; populated by the operator-side stage_assets.ps1
/// run). MUST be non-empty.
/// </param>
/// <param name="HdriEnvPath">
/// Absolute path to the staged HDRI .hdr/.exr the EEVEE-Next world uses.
/// MUST be non-empty (no procedural fallback in C3 — fail loudly).
/// </param>
/// <param name="VoicePath">Optional WAV — if present, audio is muxed into the final mp4.</param>
/// <param name="DurationSec">Target shot duration. Render encodes exactly this long.</param>
/// <param name="Camera">CameraMove from the shot plan; passed verbatim to Blender.</param>
/// <param name="Lens">Lens enum from the shot plan.</param>
/// <param name="Lighting">Lighting hint string. Passed verbatim.</param>
/// <param name="OutputPath">Final per-shot mp4 destination (atomically written).</param>
/// <param name="IntermediateDir">Directory for the silent render mp4 + temp work.</param>
/// <param name="Engine">Must be <see cref="ShotEngine.Eevee3D"/>.</param>
public sealed record EeveeXvfbShotRequest(
    string BeatId,
    IReadOnlyList<string> CharacterBlendPaths,
    string HdriEnvPath,
    string? VoicePath,
    double DurationSec,
    CameraMove Camera,
    Lens Lens,
    string Lighting,
    string OutputPath,
    string IntermediateDir,
    ShotEngine Engine);

public interface IFirstMovieEeveeXvfbDispatcher
{
    /// <summary>
    /// Drives a single Eevee3D shot end-to-end: posts to BlenderWorker's
    /// xvfb wrapper, copies the rendered silent mp4 locally, mux's audio
    /// (real WAV or silent AAC) into <paramref name="request"/>.OutputPath
    /// atomically. Throws on any underlying failure — never silently
    /// degrades. Reason-trace namespace: <c>tierc.eevee.dispatch</c>.
    /// </summary>
    Task DispatchAsync(EeveeXvfbShotRequest request, CancellationToken ct);
}
