using System;

namespace SharedLibrary.Narrative.Audience;

/// <summary>
/// BNOS Commit 14 — Heuristic Audience Model (closes critic-response gap G2).
///
/// <para>
/// Pure value-type snapshot of how the simulated viewer is feeling at one
/// point on the Time Spine. Four scalars, all locked to the unit interval
/// <c>[0, 1]</c>; immutable; equality is by value.
/// </para>
/// <list type="bullet">
///   <item><c>Engagement</c> — moment-to-moment "leaning in". Rises with hook/conflict beats, falls with flat exposition or fatigue.</item>
///   <item><c>EmotionalResonance</c> — affective hit-rate. Spikes on emotion changes, decays slowly when emotion is held.</item>
///   <item><c>CognitiveLoad</c> — how hard the viewer is working. Rises with dialogue density and conflict; recovers in Resolution.</item>
///   <item><c>Fatigue</c> — accumulated wear. Monotone-ish: rises with every beat by duration, partially relieved by Resolution phases.</item>
/// </list>
/// <para>
/// <b>Locks</b>: §I-2 deterministic (no clock / no random), §I-3 inert (no content
/// generation), and §K rule #5 budget — record + factory total under 50 LOC.
/// </para>
/// </summary>
/// <remarks>
/// ML.NET-trained audience models are explicitly REJECTED at this commit (zero
/// labelled traces today). This deterministic heuristic is the single-writer.
/// Re-entry to ML training: ≥ 5,000 labelled rows in <c>intel.AudienceTraces</c>
/// — see <c>docs/CRITIC_RESPONSE_2026-05-02.md</c> §7.
/// </remarks>
public sealed record AudienceState(
    double Engagement,
    double EmotionalResonance,
    double CognitiveLoad,
    double Fatigue)
{
    /// <summary>The opening seat: leaning in, calm, fresh.</summary>
    public static readonly AudienceState Initial =
        new(Engagement: 0.55, EmotionalResonance: 0.30, CognitiveLoad: 0.20, Fatigue: 0.0);

    /// <summary>Validating factory; rejects out-of-range scalars.</summary>
    public static AudienceState Create(double engagement, double emotionalResonance, double cognitiveLoad, double fatigue)
    {
        RequireUnit(engagement,        nameof(engagement));
        RequireUnit(emotionalResonance, nameof(emotionalResonance));
        RequireUnit(cognitiveLoad,     nameof(cognitiveLoad));
        RequireUnit(fatigue,           nameof(fatigue));
        return new AudienceState(engagement, emotionalResonance, cognitiveLoad, fatigue);
    }

    /// <summary>Returns a copy with every scalar clamped to [0, 1].</summary>
    public AudienceState Clamped() =>
        new(
            Clamp01(Engagement),
            Clamp01(EmotionalResonance),
            Clamp01(CognitiveLoad),
            Clamp01(Fatigue));

    private static double Clamp01(double v) =>
        double.IsNaN(v) ? 0d : Math.Clamp(v, 0d, 1d);

    private static void RequireUnit(double v, string name)
    {
        if (double.IsNaN(v) || v < 0d || v > 1d)
            throw new ArgumentOutOfRangeException(name, v, $"{name} must lie in [0, 1].");
    }
}
