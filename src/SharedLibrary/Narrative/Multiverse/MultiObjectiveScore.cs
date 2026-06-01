using System;

namespace SharedLibrary.Narrative.Multiverse;

/// <summary>
/// BNOS Commit 17 — Pareto-Bounded Graph Multiverse-Lite (closes critic-response gap G5).
///
/// <para>
/// Five-axis score for one variant graph. All scalars locked to <c>[0, 1]</c>;
/// pure value-type; equality by value; no clock / no random / no IO (§I-2).
/// </para>
/// <list type="bullet">
///   <item><c>AudienceFit</c> — heuristic over the C14 audience trajectory (final engagement vs. fatigue).</item>
///   <item><c>IntentFit</c> — fraction of beats whose energy posture matches the locked plan intent.</item>
///   <item><c>MemoryClosure</c> — fraction of memory threads (C15) that resolved by end-of-graph.</item>
///   <item><c>NarrativeConsistency</c> — structural integrity (no orphans, all phases represented).</item>
///   <item><c>CharacterArcCompleteness</c> — fraction of cast that appears in ≥ 2 beats.</item>
/// </list>
/// </summary>
public sealed record MultiObjectiveScore(
    double AudienceFit,
    double IntentFit,
    double MemoryClosure,
    double NarrativeConsistency,
    double CharacterArcCompleteness)
{
    public static readonly MultiObjectiveScore Zero = new(0, 0, 0, 0, 0);

    public static MultiObjectiveScore Create(
        double audienceFit, double intentFit, double memoryClosure,
        double narrativeConsistency, double characterArcCompleteness)
    {
        Require(audienceFit,              nameof(audienceFit));
        Require(intentFit,                nameof(intentFit));
        Require(memoryClosure,            nameof(memoryClosure));
        Require(narrativeConsistency,     nameof(narrativeConsistency));
        Require(characterArcCompleteness, nameof(characterArcCompleteness));
        return new MultiObjectiveScore(audienceFit, intentFit, memoryClosure, narrativeConsistency, characterArcCompleteness);
    }

    /// <summary>Weighted scalar. <see cref="MultiObjectiveWeights.Default"/> sums to 1.0.</summary>
    public double Weighted(MultiObjectiveWeights w)
    {
        ArgumentNullException.ThrowIfNull(w);
        return AudienceFit              * w.AudienceFit
             + IntentFit                * w.IntentFit
             + MemoryClosure            * w.MemoryClosure
             + NarrativeConsistency     * w.NarrativeConsistency
             + CharacterArcCompleteness * w.CharacterArcCompleteness;
    }

    /// <summary>Strict Pareto dominance — every axis ≥ and at least one strictly greater.</summary>
    public bool Dominates(MultiObjectiveScore other)
    {
        ArgumentNullException.ThrowIfNull(other);
        var allGe =
            AudienceFit              >= other.AudienceFit              &&
            IntentFit                >= other.IntentFit                &&
            MemoryClosure            >= other.MemoryClosure            &&
            NarrativeConsistency     >= other.NarrativeConsistency     &&
            CharacterArcCompleteness >= other.CharacterArcCompleteness;
        if (!allGe) return false;
        return AudienceFit              > other.AudienceFit              ||
               IntentFit                > other.IntentFit                ||
               MemoryClosure            > other.MemoryClosure            ||
               NarrativeConsistency     > other.NarrativeConsistency     ||
               CharacterArcCompleteness > other.CharacterArcCompleteness;
    }

    private static void Require(double v, string n)
    {
        if (double.IsNaN(v) || v < 0.0 || v > 1.0)
            throw new ArgumentOutOfRangeException(n, v, $"{n} must be in [0, 1].");
    }
}
