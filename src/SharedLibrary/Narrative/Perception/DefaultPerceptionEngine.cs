using System;
using System.Collections.Generic;
using System.Linq;
using SharedLibrary.Narrative.Audience;
using SharedLibrary.Narrative.Graph;

namespace SharedLibrary.Narrative.Perception;

/// <summary>
/// BNOS Phase I §2 — default heuristic <see cref="IPerceptionEngine"/>.
///
/// <para>
/// One left-to-right walk over <c>graph.Nodes</c>. At each node we:
/// </para>
/// <list type="number">
///   <item>Predict the NEXT node's phase using the running
///         <see cref="ExpectationLedger"/> (mode phase) plus a one-step
///         canonical-progression bias.</item>
///   <item>Predict whether the next node will be charged using the running
///         charged-ratio.</item>
///   <item>Append the prediction to the <see cref="PredictionLedger"/>.</item>
///   <item>Update the ledger with the actual node we just observed.</item>
/// </list>
/// <para>
/// After the walk, <see cref="SurpriseCurve.Build"/> scores each prediction
/// against the actual sequence; <see cref="MeaningMap.Build"/> walks the
/// graph once more to project per-character meaning.
/// </para>
/// <para>
/// Singleton-safe. Pure. No ML, no IO, no clock, no random.
/// </para>
/// </summary>
public sealed class DefaultPerceptionEngine : IPerceptionEngine
{
    public const string LockedName = "perception-default-v1";

    public static readonly DefaultPerceptionEngine Instance = new();

    /// <summary>Empirical cap used when normalising mean per-character meaning into <c>[0, 1]</c>.</summary>
    public const double MeaningSaturation = 1.0;

    /// <summary>Threshold at which the running charged-ratio flips the predicted charge.</summary>
    public const double ChargedPredictionThreshold = 0.5;

    public string Name => LockedName;

    public PerceptionTrace Observe(NarrativeGraph graph)
    {
        ArgumentNullException.ThrowIfNull(graph);
        var nodes = graph.Nodes;
        if (nodes.Count == 0) return PerceptionTrace.Zero;

        var ledger      = PredictionLedger.Empty;
        var expectation = ExpectationLedger.Empty;

        // Predict the NEXT node from each non-final node. (n-1) predictions total.
        for (var i = 0; i < nodes.Count - 1; i++)
        {
            var current = nodes[i];
            var charged = IsCharged(current.Emotion);
            expectation = expectation.Observe(current.Phase, charged);

            var predictedPhase   = PredictNextPhase(expectation, current.Phase);
            var predictedCharged = expectation.ChargedRatio >= ChargedPredictionThreshold;

            ledger = ledger.Append(new PredictionEntry(
                AtIndex:        i,
                ForIndex:       i + 1,
                ExpectedPhase:  predictedPhase,
                ExpectedCharged: predictedCharged));
        }

        var curve         = SurpriseCurve.Build(ledger, nodes);
        var meanSurprise  = SurpriseCurve.Mean(curve);
        var coherence     = Math.Clamp(1d - (meanSurprise / SurpriseCurve.Max), 0d, 1d);
        var stability     = ExpectationStability(expectation);
        var meaning       = MeaningMap.Build(nodes);
        var meaningDense  = Math.Clamp(MeaningMap.Mean(meaning) / MeaningSaturation, 0d, 1d);

        return new PerceptionTrace(
            Surprise:             Math.Clamp(meanSurprise / SurpriseCurve.Max, 0d, 1d),
            Coherence:            coherence,
            ExpectationStability: stability,
            MeaningDensity:       meaningDense)
        {
            Curve   = curve,
            Ledger  = ledger,
            Meaning = meaning,
        };
    }

    private static bool IsCharged(string? emotion) =>
        !string.IsNullOrWhiteSpace(emotion)
        && !DeterministicAudienceSimulator.CalmEmotions.Contains(emotion);

    /// <summary>
    /// One-step canonical-progression bias: if the running mode phase is
    /// the same as the current phase, predict the NEXT canonical phase
    /// (Hook→Setup→RisingConflict→Conflict→Peak→Resolution); otherwise
    /// predict the running mode.
    /// </summary>
    private static NarrativePhase PredictNextPhase(ExpectationLedger ledger, NarrativePhase current)
    {
        var mode = ledger.ModePhase;
        if (mode != current) return mode;

        return current switch
        {
            NarrativePhase.Hook           => NarrativePhase.Setup,
            NarrativePhase.Setup          => NarrativePhase.RisingConflict,
            NarrativePhase.RisingConflict => NarrativePhase.Conflict,
            NarrativePhase.Conflict       => NarrativePhase.Peak,
            NarrativePhase.Peak           => NarrativePhase.Resolution,
            NarrativePhase.Resolution     => NarrativePhase.Resolution,
            _                              => current,
        };
    }

    /// <summary>
    /// 1 - normalised entropy of the phase histogram. <c>1</c> = single
    /// dominant phase; <c>0</c> = perfectly uniform across all observed
    /// phases. Computed in nats then divided by log(K) where K is the
    /// number of distinct phases observed (so ratio is bounded).
    /// </summary>
    private static double ExpectationStability(ExpectationLedger ledger)
    {
        var counts = ledger.PhaseCounts;
        var total  = ledger.ObservedCount;
        if (total == 0 || counts.Count <= 1) return 1d;

        var entropy = 0d;
        foreach (var c in counts.Values)
        {
            if (c == 0) continue;
            var p = (double)c / total;
            entropy += -p * Math.Log(p);
        }
        var maxEntropy = Math.Log(counts.Count);
        if (maxEntropy <= 0d) return 1d;
        return Math.Clamp(1d - (entropy / maxEntropy), 0d, 1d);
    }
}
