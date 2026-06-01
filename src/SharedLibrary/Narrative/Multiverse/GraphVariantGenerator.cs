using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using SharedLibrary.Narrative.Graph;
using SharedLibrary.Narrative.Mutation;

namespace SharedLibrary.Narrative.Multiverse;

/// <summary>BNOS Commit 17 — produces 1–N cheap graph-level variants for one repair context.</summary>
public interface IGraphVariantGenerator
{
    IReadOnlyList<GraphVariant> Generate(NarrativeGraph graph, MutationContext context, int maxVariants);
}

/// <summary>
/// BNOS Commit 17 — locked default generator.
///
/// <para>
/// Walks <see cref="DefaultMutationStrategy"/>'s 6-link chain (or any injected
/// strategy's chain) and produces one variant per mutator that
/// <see cref="INarrativeMutator.CanApply"/> says yes to. Capped by
/// <c>maxVariants</c> (default 5) per the master spec
/// (3–5 cheap graph-level mutations, no rendering).
/// </para>
/// <para>
/// Pure / deterministic / no IO (§I-2). Same inputs ⇒ identical variant list.
/// </para>
/// </summary>
public sealed class DefaultGraphVariantGenerator : IGraphVariantGenerator
{
    /// <summary>Locked upper bound — master spec §G C17.</summary>
    public const int DefaultMaxVariants = 5;

    private readonly DefaultMutationStrategy _strategy;

    public DefaultGraphVariantGenerator() : this(DefaultMutationStrategy.Instance) { }

    public DefaultGraphVariantGenerator(DefaultMutationStrategy strategy)
    {
        _strategy = strategy ?? throw new ArgumentNullException(nameof(strategy));
    }

    public IReadOnlyList<GraphVariant> Generate(NarrativeGraph graph, MutationContext context, int maxVariants)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(context);
        if (maxVariants <= 0)
            throw new ArgumentOutOfRangeException(nameof(maxVariants), maxVariants, "maxVariants must be positive.");

        var variants = ImmutableArray.CreateBuilder<GraphVariant>();
        foreach (var mutator in _strategy.Chain)
        {
            if (variants.Count >= maxVariants) break;
            if (!mutator.CanApply(graph, context)) continue;

            MutationResult result;
            try { result = mutator.Apply(graph, context); }
            catch (MutationException) { continue; } // skip mutators that decline at runtime

            variants.Add(new GraphVariant(result.MutatedGraph, result.MutatorLabel, result.Description));
        }

        return variants.ToImmutable();
    }
}
