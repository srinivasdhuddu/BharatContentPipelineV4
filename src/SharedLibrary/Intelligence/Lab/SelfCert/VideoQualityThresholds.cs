// Bharat Cinema OS · Stage-1 Development · E0.5.S2 — Video probe thresholds.
//
// Thresholds are tier-specific (Tier A vs Tier C vs etc) and are
// supplied to the probe by the caller. <see cref="Default"/> matches
// the Tier A Lab baseline; tighter tiers override via `with`.
//
// Charter rules honoured:
//   #6 sealed record, primary-ctor only.
//   #12 honest scope: defaults are documented per axis; FacePresence
//                     defaults to 0.0 (Skipped) until E19 Casting
//                     Director writes the real morphology bindings.

namespace SharedLibrary.Intelligence.Lab.SelfCert;

/// <summary>
/// Pass thresholds for the five video axes. All scores produced by
/// the probe are normalised to [0,1] where higher is better, so a
/// verdict is Pass iff score &gt;= threshold.
/// </summary>
/// <param name="MotionEnergyMin">
///   Minimum motion-energy score (default 0.2). The probe maps raw
///   mean pixel-delta by <c>score = min(meanDelta * 10, 1)</c>, so a
///   threshold of 0.2 requires meanDelta &gt;= 0.02 — anything below
///   is flagged with <c>frozen-gradient-rejected</c>.
/// </param>
/// <param name="FrozenFrameMaxFraction">
///   Maximum allowed contiguous-frozen-run fraction (default 0.1).
///   The probe's score is <c>1 - MaxFrozenRunFraction</c>, so the
///   pass threshold passed to the verdict is <c>1 - this</c>.
/// </param>
/// <param name="ScenePacingMinScore">
///   Minimum scene-pacing score (default 0.0). Clips shorter than
///   <see cref="ScenePacingShortClipSeconds"/> emit Skipped.
/// </param>
/// <param name="ExposureMinScore">
///   Minimum exposure-balance score (default 0.3). The probe maps
///   <c>score = 1 - 2 * abs(meanLuma - 0.5)</c>, peaking at meanLuma=0.5.
/// </param>
/// <param name="FacePresenceMinFraction">
///   Minimum fraction of frames containing a detected face (default 0.0
///   = Skipped). Story-types that require characters set this &gt; 0.
/// </param>
public sealed record VideoQualityThresholds(
    double MotionEnergyMin,
    double FrozenFrameMaxFraction,
    double ScenePacingMinScore,
    double ExposureMinScore,
    double FacePresenceMinFraction)
{
    /// <summary>Minimum duration (seconds) before scenePacing is evaluated.</summary>
    public const double ScenePacingShortClipSeconds = 5.0;

    /// <summary>
    /// Tier A Lab baseline. Tighter tiers override individual axes via
    /// <c>VideoQualityThresholds.Default with { FacePresenceMinFraction = 0.8 }</c>.
    /// </summary>
    public static VideoQualityThresholds Default { get; } = new(
        MotionEnergyMin:         0.2,
        FrozenFrameMaxFraction:  0.1,
        ScenePacingMinScore:     0.0,
        ExposureMinScore:        0.3,
        FacePresenceMinFraction: 0.0);
}
