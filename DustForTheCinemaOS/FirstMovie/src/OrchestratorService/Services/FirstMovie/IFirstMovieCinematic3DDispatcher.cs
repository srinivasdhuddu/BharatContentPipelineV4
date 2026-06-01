// Cinema OS Phase X · KAN-27 (Story 3) — Cinematic3D per-shot dispatcher.
//
// Drives a single Cinematic3D shot end-to-end through:
//   1. EnvironmentFactoryService (POST /api/env/build {envId}) → templateBlendPath
//   2. Resolve pre-rigged character .blend paths via FirstMovieOptions.RiggingAssetsRoot
//      convention (operator pre-stages these via RiggingService /rig/auto-rig).
//   3. CinematicRenderService (POST /api/render/render → poll /api/render/status/{id})
//      with a minimal RenderIR carrying env + characters as Inputs and
//      camera/lens/lighting/duration as Layer params.
//   4. Copy the rendered mp4 to OutputPath; if a VoicePath is supplied,
//      mux it via IFfmpegRunner (deterministic -c:v copy).
//
// Honest scope: only Cinematic3D shots route here. TalkingCharacter3D
// stays on KAN-30. Slideshow / Parallax2_5D keep using KAN-28's dispatcher.
// Failure in any sidecar surfaces as InvalidOperationException — never a
// silent degrade.

using System.Collections.Generic;
using SharedLibrary.Director;

namespace OrchestratorService.Services.FirstMovie;

/// <summary>
/// Per-shot input for the Cinematic3D dispatcher.
/// </summary>
/// <param name="BeatId">Stable identifier — used for intermediate file names.</param>
/// <param name="EnvironmentId">EnvironmentFactoryService spec id (e.g. "ashram"). Required.</param>
/// <param name="Characters">Character ids — must each have a pre-rigged blend at <c>{RiggingAssetsRoot}/{id}.rigged.blend</c>.</param>
/// <param name="VoicePath">Optional WAV — if present, audio is muxed into the final mp4.</param>
/// <param name="DurationSec">Target shot duration. Render encodes exactly this long.</param>
/// <param name="Camera">CameraMove from the shot plan; passed verbatim to Blender.</param>
/// <param name="Lens">Lens enum from the shot plan (Wide24mm / Standard35mm / Portrait50mm / Tele85mm / Tele135mm).</param>
/// <param name="Lighting">Lighting hint string (e.g. "golden_hour", "moonlit"). Passed verbatim.</param>
/// <param name="OutputPath">Final per-shot mp4 destination (atomically written).</param>
/// <param name="IntermediateDir">Directory for the silent render mp4 + temp work.</param>
/// <param name="Engine">Must be <see cref="ShotEngine.Cinematic3D"/>.</param>
/// <param name="AssetBcp47">
/// ALS2-1 (optional) — when set together with a non-null IGlobalLibrarian
/// in the dispatcher's DI graph, character blends are resolved through
/// the librarian seam (asset.dispatch.cycles) instead of the legacy
/// hand-staged path lookup.  Null = legacy behavior preserved.
/// </param>
/// <param name="AssetHardBlockedCues">ALS2-1 (optional) hard-block cue list passed to AssetSearchSpec.</param>
public sealed record Cinematic3DShotRequest(
    string BeatId,
    string? EnvironmentId,
    IReadOnlyList<string> Characters,
    string? VoicePath,
    double DurationSec,
    CameraMove Camera,
    Lens Lens,
    string Lighting,
    string OutputPath,
    string IntermediateDir,
    ShotEngine Engine,
    string? AssetBcp47 = null,
    IReadOnlyList<string>? AssetHardBlockedCues = null);

public interface IFirstMovieCinematic3DDispatcher
{
    /// <summary>
    /// Runs EnvironmentFactory → CinematicRender (+ optional audio mux) and
    /// writes the per-shot mp4 atomically to <see cref="Cinematic3DShotRequest.OutputPath"/>.
    /// Throws on any underlying service failure — never silently degrades.
    /// </summary>
    Task DispatchAsync(Cinematic3DShotRequest request, CancellationToken ct);
}
