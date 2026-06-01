using System;
using System.Collections.Generic;
using System.Linq;
using SharedLibrary.Narrative.Graph;

namespace SharedLibrary.Narrative.Mutation;

/// <summary>
/// BNOS Commit 8a — default first-match-wins mutation strategy.
///
/// <para>
/// Out of the box the chain is:
/// </para>
/// <list type="number">
///   <item><see cref="InjectConflictNodeMutator"/> — surgical fix for tension collapse.</item>
///   <item><see cref="AdjustEnergyForIntentMutator"/> — BNOS Commit 13 — paired with <c>IntentValidator</c>.</item>
///   <item><see cref="InjectPayoffNodeMutator"/> — BNOS Commit 15 — paired with <c>MemoryClosureValidator</c>.</item>
///   <item><see cref="AdjustDurationMutator"/> — global setup-shrink fallback.</item>
///   <item><see cref="ChangeEmotionMutator"/> — surface-level rewrite when the topology is fine.</item>
///   <item><see cref="RerouteEdgeMutator"/> — last-resort topology repair.</item>
/// </list>
/// <para>
/// Order matters: the chain goes from most surgical to most invasive so a
/// healthy graph never escalates to a topology rewrite for a fixable
/// emotion gap. Tests pin the order so future additions are intentional.
/// </para>
/// </summary>
public sealed class DefaultMutationStrategy : INarrativeMutationStrategy
{
    /// <summary>Singleton with the locked default chain.</summary>
    public static readonly DefaultMutationStrategy Instance = new();

    /// <summary>Read-only view of the configured mutator chain (deterministic order).</summary>
    public IReadOnlyList<INarrativeMutator> Chain { get; }

    /// <summary>Build with the default chain (matches §C ordering).</summary>
    public DefaultMutationStrategy()
        : this(new INarrativeMutator[]
        {
            new InjectConflictNodeMutator(),
            new AdjustEnergyForIntentMutator(),
            new InjectPayoffNodeMutator(),
            new AdjustDurationMutator(),
            new ChangeEmotionMutator(),
            new RerouteEdgeMutator(),
        })
    { }

    /// <summary>Build with a custom chain (test seam — must be non-empty).</summary>
    public DefaultMutationStrategy(IEnumerable<INarrativeMutator> chain)
    {
        ArgumentNullException.ThrowIfNull(chain);
        var list = chain.ToList();
        if (list.Count == 0)
            throw new ArgumentException("Mutator chain must contain at least one mutator.", nameof(chain));
        Chain = list.AsReadOnly();
    }

    public MutationResult Repair(NarrativeGraph graph, MutationContext context)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(context);

        foreach (var mutator in Chain)
        {
            if (mutator.CanApply(graph, context))
                return mutator.Apply(graph, context);
        }

        throw new MutationException(
            context.ValidatorLabel,
            $"DefaultMutationStrategy: no mutator in chain [{string.Join(", ", Chain.Select(m => m.Label))}] " +
            $"could repair graph for validator '{context.ValidatorLabel}'.");
    }
}
