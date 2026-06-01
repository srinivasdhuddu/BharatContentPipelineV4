// Bharat Cinema OS · Stage-1 Development · E0.5.S4 — Narrative probe thresholds.

namespace SharedLibrary.Intelligence.Lab.SelfCert;

/// <summary>
/// Min-score thresholds for the four narrative axes. Same invariant
/// as the video / audio probes: a verdict is Pass iff
/// <c>score &gt;= threshold</c>.
/// </summary>
public sealed record NarrativeQualityThresholds(
    double HookMinScore,
    double KeptPromiseMinScore,
    double BeatOnMusicMinScore,
    double ReflectiveMinScore)
{
    /// <summary>
    /// Baseline: 0.5 on every axis — neutral pass bar. Tier-specific
    /// overrides via <c>with</c>.
    /// </summary>
    public static NarrativeQualityThresholds Default { get; } = new(
        HookMinScore:        0.5,
        KeptPromiseMinScore: 0.5,
        BeatOnMusicMinScore: 0.5,
        ReflectiveMinScore:  0.5);
}
