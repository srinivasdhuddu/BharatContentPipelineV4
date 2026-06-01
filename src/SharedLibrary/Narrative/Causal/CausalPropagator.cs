using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace SharedLibrary.Narrative.Causal;

/// <summary>
/// BNOS Commit 16 — single forward-pass causal propagator (closes critic-response gap G4).
///
/// <para>
/// Given a universe of <see cref="NarrativeEntity"/>, the entities active as
/// sources for one beat, and an <see cref="IInteractionRuleRegistry"/>, this
/// class computes the new <see cref="EntityState"/> map plus the ordered list
/// of causal edges produced. Bounded by <c>maxDepth</c> hops (default 3) so
/// propagation cannot explode on highly-connected universes.
/// </para>
/// <para>
/// <b>Locks</b>: §I-2 deterministic — no clock / no random / no IO; §I-3 inert
/// — produces only state &amp; edges, no narrative content; §K rule #5 — under
/// 200 LOC. Re-entrancy: the propagator does not mutate inputs.
/// </para>
/// </summary>
public static class CausalPropagator
{
    /// <summary>Default propagation cap (hops). Prevents exponential blow-up.</summary>
    public const int DefaultMaxDepth = 3;

    /// <summary>
    /// Run one beat's worth of propagation.
    /// </summary>
    public static CausalPropagationResult Propagate(
        IReadOnlyDictionary<string, NarrativeEntity> entities,
        IReadOnlyDictionary<string, EntityState> currentStates,
        IEnumerable<string> sourceEntityIds,
        IInteractionRuleRegistry registry,
        int maxDepth = DefaultMaxDepth)
    {
        if (entities is null)        throw new ArgumentNullException(nameof(entities));
        if (currentStates is null)   throw new ArgumentNullException(nameof(currentStates));
        if (sourceEntityIds is null) throw new ArgumentNullException(nameof(sourceEntityIds));
        if (registry is null)        throw new ArgumentNullException(nameof(registry));
        if (maxDepth < 0)            throw new ArgumentOutOfRangeException(nameof(maxDepth), maxDepth, "maxDepth must be >= 0.");

        var states = new Dictionary<string, EntityState>(currentStates, StringComparer.Ordinal);
        var edges  = new List<CausalEdge>();

        // Seed level 0 from the explicit source ids — sorted Ordinal for determinism.
        var current = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var id in sourceEntityIds)
        {
            if (!string.IsNullOrEmpty(id) && entities.ContainsKey(id))
                current.Add(id);
        }

        // Track (sourceId | ruleName | targetId) triples already applied to avoid re-applying within one beat.
        var fired = new HashSet<string>(StringComparer.Ordinal);

        for (int depth = 0; depth <= maxDepth && current.Count > 0; depth++)
        {
            var next = new SortedSet<string>(StringComparer.Ordinal);
            foreach (var sourceId in current)
            {
                var sourceEntity = entities[sourceId];
                var sourceState  = states.TryGetValue(sourceId, out var s) ? s : EntityState.From(sourceEntity);

                foreach (var rule in registry.Rules)
                {
                    if (rule.SourceType != sourceEntity.Type) continue;
                    if (sourceState.Energy < rule.MinSourceEnergy) continue;

                    foreach (var target in TargetsOf(entities, rule.TargetType, sourceId))
                    {
                        var triple = sourceId + "|" + rule.Name + "|" + target.Id;
                        if (!fired.Add(triple)) continue;

                        var prev = states.TryGetValue(target.Id, out var ts) ? ts : EntityState.From(target);
                        var updated = ApplyEffect(prev, rule.Effect, target.Profile.Reactivity);
                        if (StateEquals(prev, updated)) continue; // saturation: don't propagate noise.

                        states[target.Id] = updated;
                        edges.Add(new CausalEdge(sourceId, rule.Name, target.Id, rule.Effect, depth));
                        if (depth < maxDepth) next.Add(target.Id);
                    }
                }
            }
            current = next;
        }

        return new CausalPropagationResult(
            ImmutableDictionary.CreateRange(StringComparer.Ordinal, states),
            edges.ToImmutableArray());
    }

    private static IEnumerable<NarrativeEntity> TargetsOf(
        IReadOnlyDictionary<string, NarrativeEntity> entities, EntityType targetType, string excludeId) =>
        entities.Values
            .Where(e => e.Type == targetType && !string.Equals(e.Id, excludeId, StringComparison.Ordinal))
            .OrderBy(e => e.Id, StringComparer.Ordinal);

    private static EntityState ApplyEffect(EntityState prev, InteractionEffect effect, double targetReactivity)
    {
        // Reactivity scales the magnitude of the delta — fully stoic targets (Reactivity=0) absorb nothing.
        var k = InfluenceProfile.Clamp01(targetReactivity);
        return new EntityState(
            prev.EntityId,
            InfluenceProfile.Clamp01(prev.Energy     + effect.EnergyDelta     * k),
            InfluenceProfile.Clamp01(prev.Stability  + effect.StabilityDelta  * k),
            InfluenceProfile.Clamp01(prev.Aggression + effect.AggressionDelta * k),
            InfluenceProfile.Clamp01(prev.Reactivity + effect.ReactivityDelta * k));
    }

    private static bool StateEquals(EntityState a, EntityState b) =>
        a.Energy == b.Energy && a.Stability == b.Stability &&
        a.Aggression == b.Aggression && a.Reactivity == b.Reactivity;
}

/// <summary>BNOS Commit 16 — one applied (source, rule, target) edge in a propagation trace.</summary>
public sealed record CausalEdge(
    string SourceEntityId,
    string RuleName,
    string TargetEntityId,
    InteractionEffect Effect,
    int Depth);

/// <summary>BNOS Commit 16 — output of one <see cref="CausalPropagator.Propagate"/> call.</summary>
public sealed record CausalPropagationResult(
    IReadOnlyDictionary<string, EntityState> States,
    IReadOnlyList<CausalEdge> Edges);
