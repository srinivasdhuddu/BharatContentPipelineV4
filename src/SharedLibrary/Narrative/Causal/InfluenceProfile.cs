using System;

namespace SharedLibrary.Narrative.Causal;

/// <summary>
/// BNOS Commit 16 — static "personality" of a <see cref="NarrativeEntity"/>.
///
/// <para>
/// Four scalars, all locked to the unit interval <c>[0, 1]</c>. Pure value-type;
/// equality by value; no clock / no random / no IO (§I-2).
/// </para>
/// <list type="bullet">
///   <item><c>Energy</c> — how much causal force the entity radiates per beat.</item>
///   <item><c>Stability</c> — resistance to being changed by other sources (high = stoic, low = volatile).</item>
///   <item><c>Aggression</c> — how strongly its effect pushes target state up vs. down.</item>
///   <item><c>Reactivity</c> — how strongly the entity responds to incoming influence.</item>
/// </list>
/// </summary>
public sealed record InfluenceProfile(
    double Energy,
    double Stability,
    double Aggression,
    double Reactivity)
{
    /// <summary>Neutral baseline — middle of every axis.</summary>
    public static readonly InfluenceProfile Neutral =
        new(Energy: 0.5, Stability: 0.5, Aggression: 0.5, Reactivity: 0.5);

    /// <summary>Validating factory; rejects out-of-range scalars.</summary>
    public static InfluenceProfile Create(double energy, double stability, double aggression, double reactivity)
    {
        RequireUnit(energy,     nameof(energy));
        RequireUnit(stability,  nameof(stability));
        RequireUnit(aggression, nameof(aggression));
        RequireUnit(reactivity, nameof(reactivity));
        return new InfluenceProfile(energy, stability, aggression, reactivity);
    }

    /// <summary>Returns a copy with every scalar clamped to [0, 1].</summary>
    public InfluenceProfile Clamped() =>
        new(Clamp01(Energy), Clamp01(Stability), Clamp01(Aggression), Clamp01(Reactivity));

    private static void RequireUnit(double v, string n)
    {
        if (double.IsNaN(v) || v < 0.0 || v > 1.0)
            throw new ArgumentOutOfRangeException(n, v, $"{n} must be in [0, 1].");
    }

    internal static double Clamp01(double v) => v < 0.0 ? 0.0 : (v > 1.0 ? 1.0 : v);
}
