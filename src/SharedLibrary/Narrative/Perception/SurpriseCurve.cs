using System;
using System.Collections.Generic;
using System.Linq;
using SharedLibrary.Narrative.Audience;
using SharedLibrary.Narrative.Graph;

namespace SharedLibrary.Narrative.Perception;

/// <summary>
/// BNOS Phase I §2 — per-node "surprise" scalar, computed by replaying a
/// <see cref="PredictionLedger"/> against the actual graph traversal.
///
/// <para>
/// Surprise = wrong-phase contribution + wrong-charge contribution, each
/// weighted by <see cref="PhaseMissWeight"/> / <see cref="ChargeMissWeight"/>.
/// Range: <c>[0, PhaseMissWeight + ChargeMissWeight]</c>. Lower = more
/// predictable; higher = more surprising.
/// </para>
/// <para>Pure / no IO. Honours §I-2.</para>
/// </summary>
public static class SurpriseCurve
{
    public const double PhaseMissWeight  = 0.6;
    public const double ChargeMissWeight = 0.4;

    /// <summary>Total weighting of a single fully-wrong prediction.</summary>
    public const double Max = PhaseMissWeight + ChargeMissWeight;

    /// <summary>
    /// Replays <paramref name="ledger"/> against <paramref name="nodes"/>.
    /// Returns one surprise scalar per <see cref="PredictionEntry"/>, in
    /// ledger order. Predictions whose <c>ForIndex</c> is out of range are
    /// scored as <see cref="Max"/> (we predicted a node the graph never had).
    /// </summary>
    public static IReadOnlyList<double> Build(
        PredictionLedger ledger,
        IReadOnlyList<NarrativeNode> nodes)
    {
        ArgumentNullException.ThrowIfNull(ledger);
        ArgumentNullException.ThrowIfNull(nodes);

        var output = new double[ledger.Count];
        for (var i = 0; i < ledger.Count; i++)
        {
            var entry = ledger.Entries[i];
            output[i] = ScoreSingle(entry, nodes);
        }
        return output;
    }

    /// <summary>
    /// Mean surprise across the curve. Returns <c>0</c> for an empty ledger.
    /// </summary>
    public static double Mean(IReadOnlyList<double> curve)
    {
        ArgumentNullException.ThrowIfNull(curve);
        if (curve.Count == 0) return 0d;
        return curve.Sum() / curve.Count;
    }

    private static double ScoreSingle(PredictionEntry entry, IReadOnlyList<NarrativeNode> nodes)
    {
        if (entry.ForIndex < 0 || entry.ForIndex >= nodes.Count)
            return Max;

        var actual = nodes[entry.ForIndex];
        var actualCharged = !string.IsNullOrWhiteSpace(actual.Emotion)
                            && !DeterministicAudienceSimulator.CalmEmotions.Contains(actual.Emotion);

        var miss = 0d;
        if (actual.Phase != entry.ExpectedPhase) miss += PhaseMissWeight;
        if (actualCharged != entry.ExpectedCharged) miss += ChargeMissWeight;
        return miss;
    }
}
