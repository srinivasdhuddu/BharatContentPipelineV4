using System;
using System.Collections.Generic;
using System.Linq;
using SharedLibrary.Narrative.Graph;

namespace SharedLibrary.Narrative.Causal;

/// <summary>
/// BNOS Commit 16b — active influence source.
///
/// <para>
/// Replaces the passive WorldService stub. Reads <see cref="NarrativeNode"/>
/// payload tags to discover which entities are present as causal sources for
/// each beat (locked tag key <see cref="CausalTagKeys.EntitySources"/> — comma-
/// separated entity ids), then runs <see cref="CausalPropagator.Propagate"/>
/// to advance the state map and accumulate the causal edge trace.
/// </para>
/// <para>
/// <b>Locks</b>: §I-2 deterministic — no clock / no random / no IO.
/// §I-3 inert — never mutates the graph; only state &amp; edges.
/// §K rule #5 — under 90 LOC.
/// </para>
/// </summary>
public static class WorldInfluenceSource
{
    /// <summary>Parses the node payload's <c>entity.sources</c> tag into a clean id list.</summary>
    public static IReadOnlyList<string> SourcesOf(NarrativeNode node)
    {
        if (node is null) throw new ArgumentNullException(nameof(node));
        if (node.Payload?.Tags is null) return Array.Empty<string>();
        if (!node.Payload.Tags.TryGetValue(CausalTagKeys.EntitySources, out var raw)) return Array.Empty<string>();
        if (string.IsNullOrWhiteSpace(raw)) return Array.Empty<string>();

        return raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                  .Where(s => !string.IsNullOrWhiteSpace(s))
                  .Distinct(StringComparer.Ordinal)
                  .OrderBy(s => s, StringComparer.Ordinal)
                  .ToArray();
    }

    /// <summary>
    /// Advance the state map by one beat — runs the propagator with the node's declared sources.
    /// </summary>
    public static CausalPropagationResult AdvanceBeat(
        IReadOnlyDictionary<string, NarrativeEntity> entities,
        IReadOnlyDictionary<string, EntityState> currentStates,
        NarrativeNode node,
        IInteractionRuleRegistry registry,
        int maxDepth = CausalPropagator.DefaultMaxDepth)
    {
        var sources = SourcesOf(node);
        return CausalPropagator.Propagate(entities, currentStates, sources, registry, maxDepth);
    }
}
