// Bharat Cinema OS - Phase M7b - CinematicLiveMovieReceipt.
//
// Signed attestation that a real Blender 5.1 + ffmpeg pipeline
// produced a watchable final.mp4 for the locked T7/N1/F1 cell,
// cross-bound to the signed M7a CinematicMovieReceipt.
//
// Per vow 8 (never silent substitution), the receipt records
// HONESTLY which content mode produced the visual leg:
//
//   procedural-standins-v1
//     Real Blender EEVEE-Next render at 1920x1080 using a
//     self-contained procedural scene (two coloured character
//     stand-ins for the lead/companion characters over a stylised plane). The
//     real lead+companion+battlefield 3D asset library is NOT
//     yet bundled with the repo; that real-asset cinema rerun
//     is tracked as substitution-debt D-T7-ASSETS.
//
// The audio leg is the genuine M5 BGM bytes plus the M6 voice
// verse bytes - both produced by the pure deterministic Mix()
// kernels with no env gate. No audio substitution is ever
// applied.
//
// Reason-trace Ns = "cinema.movie.t7.live".
// Schema tag      = "cinema.movie.t7.live.v1".

namespace SharedLibrary.Intelligence.Movie.V1.Live;

/// <summary>
/// Sealed signed attestation of one live cinematic-movie render.
/// Cross-binds to the signed M7a CinematicMovieReceipt via
/// <see cref="SourceMovieHashBlake2b"/>.
/// </summary>
public sealed record CinematicLiveMovieReceipt(
    string Schema,
    string StoryAxisTag,
    string NativityAxisTag,
    string FormatAxisTag,
    string ContentMode,
    string BlenderEngine,
    int    BlenderRenderSamples,
    int    VisualWidthPx,
    int    VisualHeightPx,
    int    FrameCount,
    int    FramesPerSecond,
    double DurationSeconds,
    int    AudioSampleRate,
    int    AudioChannelCount,
    int    AudioBitDepth,
    string SourceMovieHashBlake2b,
    string MixedAudioWavBytesHashBlake2b,
    string FinalMp4RelPath,
    long   FinalMp4Bytes,
    string FinalMp4HashBlake2b,
    string LiveMovieHashBlake2b,
    string Reason,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.movie.t7.live.v1";

    /// <summary>
    /// Honest content mode tag - procedural stand-ins for the real
    /// T7 character assets. Retires when D-T7-ASSETS closes.
    /// </summary>
    public const string ContentModeProceduralStandins = "procedural-standins-v1";

    /// <summary>Blender engine tag (kept stable across renders).</summary>
    public const string EngineEeveeNext = "BLENDER_EEVEE";
}
