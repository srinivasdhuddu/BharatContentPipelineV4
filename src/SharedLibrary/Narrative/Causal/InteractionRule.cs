using System;

namespace SharedLibrary.Narrative.Causal;

/// <summary>
/// BNOS Commit 16 — one (SourceType × TargetType × condition) → effect rule in
/// the deterministic interaction DSL. Explicitly NOT physics: this is a
/// narrative-grade approximation of how one entity bends another's state for
/// the purpose of camera focus, audience modelling, and validators.
/// </summary>
/// <param name="Name">Stable rule id (e.g. "storm-rattles-human").</param>
/// <param name="SourceType">Locked species this rule fires from.</param>
/// <param name="TargetType">Locked species this rule applies to.</param>
/// <param name="MinSourceEnergy">Threshold gate on the source's current Energy axis.</param>
/// <param name="Effect">Delta applied to the target's state.</param>
public sealed record InteractionRule(
    string Name,
    EntityType SourceType,
    EntityType TargetType,
    double MinSourceEnergy,
    InteractionEffect Effect)
{
    public static InteractionRule Create(
        string name,
        EntityType sourceType,
        EntityType targetType,
        double minSourceEnergy,
        InteractionEffect effect)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("name is required.", nameof(name));
        if (double.IsNaN(minSourceEnergy) || minSourceEnergy < 0.0 || minSourceEnergy > 1.0)
            throw new ArgumentOutOfRangeException(nameof(minSourceEnergy), minSourceEnergy, "minSourceEnergy must be in [0, 1].");
        if (effect is null)
            throw new ArgumentNullException(nameof(effect));
        return new InteractionRule(name, sourceType, targetType, minSourceEnergy, effect);
    }
}
