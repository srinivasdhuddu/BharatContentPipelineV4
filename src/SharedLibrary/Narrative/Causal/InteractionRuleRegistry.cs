using System.Collections.Generic;
using System.Collections.Immutable;

namespace SharedLibrary.Narrative.Causal;

/// <summary>
/// BNOS Commit 16 — read-only registry of locked default <see cref="InteractionRule"/>s.
///
/// <para>
/// <b>Lock</b>: the default rule list and its order are pinned by
/// <c>InteractionRuleRegistryTests.Defaults_Are_Locked_Order</c>. Any change
/// here must update that test in the same commit (§K rule #5 governance).
/// </para>
/// <para>
/// Order matters: <see cref="CausalPropagator"/> evaluates rules in registry
/// order so the produced trace is deterministic for replay.
/// </para>
/// </summary>
public interface IInteractionRuleRegistry
{
    IReadOnlyList<InteractionRule> Rules { get; }
}

/// <summary>The locked default registry. Inject a custom <see cref="IInteractionRuleRegistry"/> for tests.</summary>
public sealed class DefaultInteractionRuleRegistry : IInteractionRuleRegistry
{
    public IReadOnlyList<InteractionRule> Rules { get; }

    public DefaultInteractionRuleRegistry()
    {
        Rules = ImmutableArray.Create(
            // 1) Strong storm rattles a human → stability ↓, reactivity ↑.
            InteractionRule.Create(
                name: "nature-rattles-human",
                sourceType: EntityType.Nature,
                targetType: EntityType.Human,
                minSourceEnergy: 0.6,
                effect: new InteractionEffect(EnergyDelta: 0.0, StabilityDelta: -0.2, AggressionDelta: 0.0, ReactivityDelta: 0.15)),

            // 2) Strong storm spooks an animal → energy ↑, stability ↓.
            InteractionRule.Create(
                name: "nature-spooks-animal",
                sourceType: EntityType.Nature,
                targetType: EntityType.Animal,
                minSourceEnergy: 0.5,
                effect: new InteractionEffect(EnergyDelta: 0.15, StabilityDelta: -0.2, AggressionDelta: 0.0, ReactivityDelta: 0.2)),

            // 3) Aggressive human pushes another human → reactivity ↑, stability ↓.
            InteractionRule.Create(
                name: "human-pressures-human",
                sourceType: EntityType.Human,
                targetType: EntityType.Human,
                minSourceEnergy: 0.5,
                effect: new InteractionEffect(EnergyDelta: 0.05, StabilityDelta: -0.1, AggressionDelta: 0.05, ReactivityDelta: 0.1)),

            // 4) Energetic human handles an object → object's reactivity ↑.
            InteractionRule.Create(
                name: "human-charges-material",
                sourceType: EntityType.Human,
                targetType: EntityType.Material,
                minSourceEnergy: 0.5,
                effect: new InteractionEffect(EnergyDelta: 0.1, StabilityDelta: 0.0, AggressionDelta: 0.0, ReactivityDelta: 0.15)),

            // 5) Charged material reacts back on a human → reactivity ↑.
            InteractionRule.Create(
                name: "material-startles-human",
                sourceType: EntityType.Material,
                targetType: EntityType.Human,
                minSourceEnergy: 0.6,
                effect: new InteractionEffect(EnergyDelta: 0.0, StabilityDelta: -0.05, AggressionDelta: 0.0, ReactivityDelta: 0.1)),

            // 6) Spooked animal influences a human → reactivity ↑.
            InteractionRule.Create(
                name: "animal-alerts-human",
                sourceType: EntityType.Animal,
                targetType: EntityType.Human,
                minSourceEnergy: 0.55,
                effect: new InteractionEffect(EnergyDelta: 0.05, StabilityDelta: -0.05, AggressionDelta: 0.0, ReactivityDelta: 0.1))
        );
    }
}
