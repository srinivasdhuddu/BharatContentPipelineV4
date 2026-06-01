// Bharat Cinema OS · Stage-1 Development · E0.5.S1 — Self-Cert
// Perception Spine, axis constants. Single source of truth for the
// 13 axes the spine emits per shot.
//
// Charter rules honoured:
//   #5 reason-trace: Ns echoed in every Reason.
//   #7 pure static, no instance state.
//   #12 honest scope: voice axes are symbolic-only pre-E9; the real
//                     audience subconscious twin supersedes them at
//                     E9 (see CINEMA_OS_DEVELOPMENT_LOCK_PLAN §E0.5).

using System.Collections.Immutable;

namespace SharedLibrary.Intelligence.Lab.SelfCert;

/// <summary>
/// Frozen axis constants for the Self-Cert Perception Spine.
/// Strings are part of the receipt schema and MUST NOT change once
/// a receipt has been signed in the wild — they participate in the
/// canonical-JSON byte stream that the RSA signature covers.
/// </summary>
public static class SelfCertAxis
{
    private const string Ns = "cinema.dev.selfcert.scaffold";

    // Video probe axes (S2).
    public const string VideoMotionEnergy   = "video.motionEnergy";
    public const string VideoFrozenFrame    = "video.frozenFrame";
    public const string VideoScenePacing    = "video.scenePacing";
    public const string VideoExposure       = "video.exposure";
    public const string VideoFacePresence   = "video.facePresence";

    // Audio probe axes (S3).
    public const string AudioLufs           = "audio.lufs";
    public const string AudioTruePeak       = "audio.truePeak";
    public const string AudioSilenceRatio   = "audio.silenceRatio";
    public const string AudioVoiceVsMusic   = "audio.voiceVsMusic";

    // Narrative probe axes (S4) — lifters from sealed P0e/i/j/k.
    public const string NarrativeHook         = "narrative.hook";
    public const string NarrativeKeptPromise  = "narrative.keptPromise";
    public const string NarrativeBeatOnMusic  = "narrative.beatOnMusic";
    public const string NarrativeReflective   = "narrative.reflective";

    // Verdict literals — all receipts carry one of these.
    public const string VerdictPass    = "Pass";
    public const string VerdictFail    = "Fail";
    public const string VerdictSkipped = "Skipped";
    public const string VerdictFrozen  = "Frozen"; // CIL #4 privacy freeze

    // Aggregate-level verdicts (S5).
    public const string AggregatePass      = "Pass";
    public const string AggregateRegenAxis = "RegenAxis";
    public const string AggregateFail      = "Fail";
    public const string AggregateFrozen    = "Frozen";

    /// <summary>
    /// All 13 axis identifiers in declaration order. Stable across
    /// runs and OSes; used in tests + introspection.
    /// </summary>
    public static readonly ImmutableArray<string> All = ImmutableArray.Create(
        VideoMotionEnergy,
        VideoFrozenFrame,
        VideoScenePacing,
        VideoExposure,
        VideoFacePresence,
        AudioLufs,
        AudioTruePeak,
        AudioSilenceRatio,
        AudioVoiceVsMusic,
        NarrativeHook,
        NarrativeKeptPromise,
        NarrativeBeatOnMusic,
        NarrativeReflective);

    public static string Reason(string axis, string detail)
        => $"{Ns}|axis={axis}|{detail}";
}
