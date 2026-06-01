// Bharat Cinema OS - Phase M7a - CinematicMovieReceipt.
//
// Sealed signed cross-bind that closes the audit trail of the
// final watchable cinema artefact for the locked T7/N1/F1 cell:
//
//   visual leg  = ThirtySecondDemoReceipt (I4 / Epic Rpr) - already
//                 cross-binds I2 frame bundles + CTVE-6 demo
//                 authorisations for N beats. Carries the global
//                 lead+companion+env motion proof.
//   BGM leg     = MixedBgmReceipt (M5 / Esp) - single mono 22050 Hz
//                 master WAV covering the full demo runtime.
//   voice leg   = N x VoiceVerseReceipt (M6 / Voice) - one signed
//                 verse per beat in the SAME ordinal order as the
//                 demo's beat list, with BeatId equality enforced
//                 between voice receipts and the demo's CTVE-6
//                 authorisation BeatIds (carried indirectly via
//                 BeatIdMerkleHashBlake2b below).
//
// Reason-trace Ns = "cinema.movie.t7".
// Schema tag      = "cinema.movie.t7.v1".
//
// This receipt is the FINAL signed primitive of the Phase-M Real
// Cinematic Output stack. The actual final.mp4 stitching (real
// Blender frame PNGs + ffmpeg audio mux) is the M7b live leg,
// gated on RUN_REAL_RENDER=1 AND `blender` being available on
// PATH. Per vow 8, if either prerequisite is missing the live
// leg throws explicitly; we NEVER silently fall back to a
// placeholder mp4.

using System.Collections.Generic;
using SharedLibrary.Intelligence.Esp.V1;
using SharedLibrary.Intelligence.Rpr.V1;
using SharedLibrary.Intelligence.Voice.V1;

namespace SharedLibrary.Intelligence.Movie.V1;

public sealed record CinematicMovieReceipt(
    string Schema,
    string StoryAxisTag,
    string NativityAxisTag,
    string FormatAxisTag,
    int BeatCount,
    int FramesPerSecond,
    int TotalFrames,
    double TotalSeconds,
    double RequiredSeconds,
    int VisualWidthPx,
    int VisualHeightPx,
    int AudioSampleRate,
    int AudioChannelCount,
    int AudioBitDepth,
    double BgmDurationSeconds,
    double VoiceTotalDurationSeconds,
    string DemoHashBlake2b,
    string MixedBgmHashBlake2b,
    string VoiceVerseMerkleHashBlake2b,
    string BeatIdMerkleHashBlake2b,
    string MovieHashBlake2b,
    string Reason,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.movie.t7.v1";

    /// <summary>Locked story axis for the M-phase deliverable.</summary>
    public const string LockedStoryAxisTag = "T7-krishna-arjuna"; // QUARANTINE-PILOT: FirstMovie pilot reference (U.3)

    /// <summary>Locked nativity (Telugu) axis for the M-phase deliverable.</summary>
    public const string LockedNativityAxisTag = "N1-telugu";

    /// <summary>Locked format axis (full 3D runtime cinema).</summary>
    public const string LockedFormatAxisTag = "F1-full-3d-runtime-cinema";

    /// <summary>Minimum required runtime for the watchable demo.</summary>
    public const double DefaultRequiredSeconds = 30.0;

    /// <summary>Visual master rate.</summary>
    public const int DefaultFramesPerSecond = 30;

    /// <summary>Cinematic frame dimensions (1080p).</summary>
    public const int RequiredVisualWidthPx = 1920;
    public const int RequiredVisualHeightPx = 1080;

    /// <summary>Cinema audio is 22050 Hz mono signed 16-bit LE PCM.</summary>
    public const int RequiredAudioSampleRate = 22050;
    public const int RequiredAudioChannelCount = 1;
    public const int RequiredAudioBitDepth = 16;
}

/// <summary>
/// Aggregate input package - one entry per beat, in playback
/// order. Used by <see cref="CinematicMovieAssembler.Compose"/>.
/// </summary>
public sealed record CinematicMovieBeat(
    string BeatId,
    VoiceVerseReceipt Voice);

public sealed record CinematicMovieInput(
    ThirtySecondDemoReceipt Demo,
    MixedBgmReceipt MixedBgm,
    IReadOnlyList<CinematicMovieBeat> Beats);
