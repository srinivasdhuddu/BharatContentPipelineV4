namespace SharedLibrary.Narrative.State;

/// <summary>
/// BNOS Layer 3 — the three energy scalars the Narrative VM tracks at every step.
///
/// Every value is conceptually in the band <c>[0.0, 1.5]</c>:
/// <list type="bullet">
///   <item><c>0.0</c> = absent</item>
///   <item><c>1.0</c> = expected ceiling</item>
///   <item><c>1.0..1.5</c> = saturation band; the VM normalises back below 1.0 when it sees these</item>
/// </list>
/// All three are deliberately scalars (not enums). Cinematic physics work in real numbers,
/// not labels.
/// </summary>
/// <remarks>Source: "Cinematic OS Development.docx" §5 — Narrative Energy Model.</remarks>
public sealed record EnergyState(
    double Tension,
    double Conflict,
    double DialoguePressure)
{
    /// <summary>The opening state of any story — neutral, calm.</summary>
    public static readonly EnergyState Neutral = new(0.0, 0.0, 0.0);

    /// <summary>Hard ceiling above which the VM <c>Normalize</c>s back into the [0,1] band.</summary>
    public const double SaturationCeiling = 1.5;

    /// <summary>Lower bound — energies are non-negative scalars.</summary>
    public const double MinimumValue = 0.0;

    /// <summary>
    /// Conceptual aggregate intensity used by pacing &amp; shot-density decisions
    /// downstream of the VM. Never used inside this commit — defined for callers.
    /// </summary>
    public double TotalEnergy => Tension + Conflict + DialoguePressure;

    /// <summary>Returns a clamped copy where every scalar is in [<see cref="MinimumValue"/>, <see cref="SaturationCeiling"/>].</summary>
    public EnergyState Clamped() =>
        new(
            Tension: System.Math.Clamp(Tension, MinimumValue, SaturationCeiling),
            Conflict: System.Math.Clamp(Conflict, MinimumValue, SaturationCeiling),
            DialoguePressure: System.Math.Clamp(DialoguePressure, MinimumValue, SaturationCeiling));
}
