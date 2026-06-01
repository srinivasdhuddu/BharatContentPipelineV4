using System;
using SharedLibrary.Cognitive;

namespace SharedLibrary.Fusion;

/// <summary>
/// LEVEL3 Phase 13.1 — bounded intent nudge proposed by the cognitive
/// layer for the deterministic <c>RecipeBuilder</c>. Each axis is
/// clamped by <see cref="Validated"/> to <c>[-0.25, +0.25]</c> so the
/// fused recipe can never deviate by more than a quarter from the
/// deterministic baseline. The cognitive layer is proposal-only; the
/// deterministic kernels still own the verdict.
/// </summary>
public sealed record IntentDelta(
    double PaceDelta,
    double ToneDelta,
    double EnergyDelta)
{
    /// <summary>The bound enforced by <see cref="Validated"/>.</summary>
    public const double MaxAbsDelta = 0.25;

    public static readonly IntentDelta Identity = new(0.0, 0.0, 0.0);

    /// <summary>True when every axis is exactly zero.</summary>
    public bool IsIdentity => PaceDelta == 0.0 && ToneDelta == 0.0 && EnergyDelta == 0.0;

    /// <summary>Returns a clamped copy. Non-finite inputs collapse to 0.0
    /// (NaN/Inf can never propagate into a fused recipe).</summary>
    public IntentDelta Validated()
    {
        static double C(double v) =>
            !double.IsFinite(v) ? 0.0 :
            v < -MaxAbsDelta ? -MaxAbsDelta :
            v >  MaxAbsDelta ?  MaxAbsDelta : v;
        return new IntentDelta(C(PaceDelta), C(ToneDelta), C(EnergyDelta));
    }

    /// <summary>Convenience constructor from an <see cref="IntentVector"/>
    /// translation pair — the bounded difference between two intents on
    /// the symbolic 3×3×3 grid mapped onto <c>[-1, +1]</c> per axis and
    /// then clamped through <see cref="Validated"/>.</summary>
    public static IntentDelta FromIntentShift(IntentVector from, IntentVector to)
    {
        if (from is null) throw new ArgumentNullException(nameof(from));
        if (to is null) throw new ArgumentNullException(nameof(to));
        from.Validated();
        to.Validated();
        static int Pace(string p)  => p == "fast" ? 1 : p == "slow" ? -1 : 0;
        static int Tone(string t)  => t == "urgent" ? 1 : t == "warm" ? -1 : 0;
        static int Audi(string a)  => a == "fan" ? 1 : a == "learner" ? -1 : 0;
        var d = new IntentDelta(
            PaceDelta:   (Pace(to.Pace)     - Pace(from.Pace))     * 0.25,
            ToneDelta:   (Tone(to.Tone)     - Tone(from.Tone))     * 0.25,
            EnergyDelta: (Audi(to.Audience) - Audi(from.Audience)) * 0.25);
        return d.Validated();
    }
}
