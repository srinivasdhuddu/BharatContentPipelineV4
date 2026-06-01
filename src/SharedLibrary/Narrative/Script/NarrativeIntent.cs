using System;

namespace SharedLibrary.Narrative.Script;

/// <summary>
/// BNOS Commit 13 — Intent Primitives Layer (closes critic-response gap G1).
///
/// <para>
/// A locked, deterministic projection of the "why this story exists" intent the plan was
/// authored under. Lives on <see cref="NarrativePlan"/> as an optional record so existing
/// plans (Commits 1–12) keep working unchanged — the intent-aware self-correction loop
/// only activates when a plan carries non-null intent.
/// </para>
/// <para>
/// Pure data; immutable; equality is by value. All scalar fields lie in the unit interval
/// <c>[0, 1]</c>; <see cref="Theme"/> and <see cref="CoreConflict"/> are non-empty free text
/// (used for diagnostics + provenance).
/// </para>
/// </summary>
/// <param name="Theme">One-line theme statement (e.g. <c>"loyalty over ambition"</c>). Required.</param>
/// <param name="CoreConflict">One-line conflict statement (e.g. <c>"loyal son vs. usurping uncle"</c>). Required.</param>
/// <param name="StakesLevel">Locked stakes magnitude in [0, 1]. <c>0</c> = ambient, <c>1</c> = existential.</param>
/// <param name="Urgency">Locked urgency in [0, 1]. <c>0</c> = open-ended, <c>1</c> = ticking-clock.</param>
/// <param name="EmotionalWeight">Locked emotional weight in [0, 1]. <c>0</c> = light, <c>1</c> = heavy.</param>
public sealed record NarrativeIntent(
    string Theme,
    string CoreConflict,
    double StakesLevel,
    double Urgency,
    double EmotionalWeight)
{
    /// <summary>Validating factory; rejects blank text and out-of-range scalars.</summary>
    public static NarrativeIntent Create(
        string theme,
        string coreConflict,
        double stakesLevel,
        double urgency,
        double emotionalWeight)
    {
        if (string.IsNullOrWhiteSpace(theme))
            throw new ArgumentException("Theme must be non-empty.", nameof(theme));
        if (string.IsNullOrWhiteSpace(coreConflict))
            throw new ArgumentException("CoreConflict must be non-empty.", nameof(coreConflict));
        RequireUnit(stakesLevel, nameof(stakesLevel));
        RequireUnit(urgency, nameof(urgency));
        RequireUnit(emotionalWeight, nameof(emotionalWeight));
        return new NarrativeIntent(theme, coreConflict, stakesLevel, urgency, emotionalWeight);
    }

    private static void RequireUnit(double v, string name)
    {
        if (double.IsNaN(v) || v < 0d || v > 1d)
            throw new ArgumentOutOfRangeException(name, v, $"{name} must lie in [0, 1].");
    }
}
