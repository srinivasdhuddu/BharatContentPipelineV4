// Bharat Cinema OS · Stage-1 Development · E0.5.S3 — Audio probe thresholds.

namespace SharedLibrary.Intelligence.Lab.SelfCert;

/// <summary>
/// Pass thresholds for the four audio axes. Same invariant as
/// <see cref="VideoQualityThresholds"/>: a verdict is Pass iff the
/// probe's normalised score is &gt;= the supplied threshold (plus, for
/// LUFS and TruePeak, a hard window-membership check).
/// </summary>
/// <param name="LufsTargetLufs">
///   EBU R128 integrated-loudness target in LUFS (negative). Default
///   -14 LUFS (streaming master). Broadcast tier overrides to -23.
/// </param>
/// <param name="LufsToleranceLufs">
///   Symmetric tolerance window around target in LUFS. Default ±2.
/// </param>
/// <param name="LufsMinScore">
///   Minimum LUFS score after window-fit (default 0.0). Anything
///   outside the tolerance window also fails regardless of score.
/// </param>
/// <param name="TruePeakCeilingDbTp">
///   True-peak ceiling in dBTP (default -1.0 — 1 dB headroom).
///   Pass requires `peak &lt;= ceiling`.
/// </param>
/// <param name="TruePeakMinScore">
///   Minimum true-peak score after ceiling-fit (default 1.0 — no
///   overshoot tolerated).
/// </param>
/// <param name="SilenceRatioMaxFraction">
///   Max allowed silence fraction (default 0.15). The verdict's
///   threshold field is encoded as <c>1 - this</c> so the
///   `score &gt;= threshold` invariant holds.
/// </param>
/// <param name="VoiceVsMusicMinFraction">
///   Minimum voice fraction required (default 0.0 = Skipped — non-
///   character stories or extractor that cannot classify).
/// </param>
public sealed record AudioQualityThresholds(
    double LufsTargetLufs,
    double LufsToleranceLufs,
    double LufsMinScore,
    double TruePeakCeilingDbTp,
    double TruePeakMinScore,
    double SilenceRatioMaxFraction,
    double VoiceVsMusicMinFraction)
{
    /// <summary>
    /// Streaming-master defaults. Broadcast tier should override
    /// LufsTargetLufs to -23 via <c>with</c>.
    /// </summary>
    public static AudioQualityThresholds Default { get; } = new(
        LufsTargetLufs:          -14.0,
        LufsToleranceLufs:         2.0,
        LufsMinScore:              0.0,
        TruePeakCeilingDbTp:      -1.0,
        TruePeakMinScore:          1.0,
        SilenceRatioMaxFraction:   0.15,
        VoiceVsMusicMinFraction:   0.0);
}
