using System;
using System.Collections.Generic;
using System.Linq;
using SharedLibrary.Narrative.Graph;

namespace SharedLibrary.Narrative.Perception;

/// <summary>
/// BNOS Phase I §2 — running expectation about which phase comes next.
///
/// <para>
/// Maintained as a phase-frequency histogram across the graph walked so
/// far. Used by <see cref="DefaultPerceptionEngine"/> to predict the next
/// node's phase as "the phase most often seen recently, with a one-step
/// monotone bias toward the next canonical phase".
/// </para>
/// <para>
/// Pure / immutable. Every update returns a new ledger.
/// </para>
/// </summary>
public sealed class ExpectationLedger
{
    public static readonly ExpectationLedger Empty = new(
        new Dictionary<NarrativePhase, int>(),
        chargedCount: 0,
        observedCount: 0);

    private readonly IReadOnlyDictionary<NarrativePhase, int> _phaseCounts;
    public int ChargedCount  { get; }
    public int ObservedCount { get; }

    private ExpectationLedger(
        IReadOnlyDictionary<NarrativePhase, int> phaseCounts,
        int chargedCount,
        int observedCount)
    {
        _phaseCounts   = phaseCounts;
        ChargedCount   = chargedCount;
        ObservedCount  = observedCount;
    }

    /// <summary>Phase histogram across observed nodes.</summary>
    public IReadOnlyDictionary<NarrativePhase, int> PhaseCounts => _phaseCounts;

    /// <summary>
    /// Fraction of observed nodes that carried a charged (non-calm) emotion.
    /// Returns <c>0</c> for an empty ledger.
    /// </summary>
    public double ChargedRatio =>
        ObservedCount == 0 ? 0d : (double)ChargedCount / ObservedCount;

    /// <summary>
    /// The most-observed phase so far, or <see cref="NarrativePhase.Setup"/>
    /// for an empty ledger. Ties broken in declaration order
    /// (Hook &lt; Setup &lt; ... &lt; Resolution).
    /// </summary>
    public NarrativePhase ModePhase
    {
        get
        {
            if (_phaseCounts.Count == 0) return NarrativePhase.Setup;
            return _phaseCounts
                .OrderByDescending(kv => kv.Value)
                .ThenBy(kv => (int)kv.Key)
                .First().Key;
        }
    }

    /// <summary>
    /// Returns a new ledger with the supplied observation incorporated.
    /// </summary>
    public ExpectationLedger Observe(NarrativePhase phase, bool charged)
    {
        var dict = new Dictionary<NarrativePhase, int>(_phaseCounts);
        dict[phase] = dict.TryGetValue(phase, out var c) ? c + 1 : 1;
        return new ExpectationLedger(
            dict,
            ChargedCount + (charged ? 1 : 0),
            ObservedCount + 1);
    }
}
