using System;

namespace SharedLibrary.Narrative.Causal;

/// <summary>
/// BNOS Commit 16 — dynamic per-entity state under the same four axes as
/// <see cref="InfluenceProfile"/>. Mutated only by <see cref="CausalPropagator"/>;
/// pure value-type; immutable.
/// </summary>
public sealed record EntityState(
    string EntityId,
    double Energy,
    double Stability,
    double Aggression,
    double Reactivity)
{
    /// <summary>Seeds the dynamic state from an entity's static profile.</summary>
    public static EntityState From(NarrativeEntity entity)
    {
        if (entity is null) throw new ArgumentNullException(nameof(entity));
        return new EntityState(
            entity.Id,
            entity.Profile.Energy,
            entity.Profile.Stability,
            entity.Profile.Aggression,
            entity.Profile.Reactivity);
    }

    /// <summary>Returns a copy with every scalar clamped to [0, 1].</summary>
    public EntityState Clamped() =>
        new(EntityId,
            InfluenceProfile.Clamp01(Energy),
            InfluenceProfile.Clamp01(Stability),
            InfluenceProfile.Clamp01(Aggression),
            InfluenceProfile.Clamp01(Reactivity));

    /// <summary>
    /// Scalar magnitude of the entity's current influence — used by the
    /// CameraOrchestrator (Commit 16b) to pick a focus when no human-centric
    /// focus is set. Mean of the four axes; deterministic; no clock / no IO.
    /// </summary>
    public double InfluenceMagnitude() =>
        (Energy + Stability + Aggression + Reactivity) * 0.25;
}
