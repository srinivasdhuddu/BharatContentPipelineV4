using System.Collections.Generic;

namespace SharedLibrary.Narrative.Perception;

/// <summary>
/// BNOS Phase I §2 — output of <see cref="IPerceptionEngine.Observe"/>.
///
/// <para>
/// Four read-only scalars summarising a graph's perceptual shape.
/// All four are in the <c>[0, 1]</c> range (clamped on construction)
/// so they compose cleanly with <see cref="Multiverse.MultiObjectiveScore"/>
/// without changing the existing 5-axis math.
/// </para>
/// <para>
/// Pure value record. No clock, no random.
/// </para>
/// </summary>
/// <param name="Surprise">Mean surprise across the prediction ledger. Higher = more unpredictable.</param>
/// <param name="Coherence">1 − mean surprise, clamped. Higher = more predictable / better-flowing.</param>
/// <param name="ExpectationStability">Phase-distribution concentration. <c>1</c> = single dominant phase; <c>0</c> = perfectly uniform spread.</param>
/// <param name="MeaningDensity">Mean meaning per character (see <see cref="MeaningMap"/>) divided by an empirical cap of 1 to land in <c>[0, 1]</c>.</param>
public sealed record PerceptionTrace(
    double Surprise,
    double Coherence,
    double ExpectationStability,
    double MeaningDensity)
{
    public static readonly PerceptionTrace Zero = new(0d, 0d, 0d, 0d);

    /// <summary>
    /// Per-prediction surprise curve in ledger order. Optional — a default
    /// engine may leave this empty if it skipped curve materialisation.
    /// </summary>
    public IReadOnlyList<double> Curve { get; init; } = System.Array.Empty<double>();

    /// <summary>Underlying ledger (for debugging / replay).</summary>
    public PredictionLedger Ledger { get; init; } = PredictionLedger.Empty;

    /// <summary>Per-character meaning map (for debugging / replay).</summary>
    public IReadOnlyDictionary<string, double> Meaning { get; init; } =
        new Dictionary<string, double>(System.StringComparer.OrdinalIgnoreCase);
}
