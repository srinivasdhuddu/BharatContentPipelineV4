using System;

namespace SharedLibrary.Narrative.Multiverse;

/// <summary>
/// BNOS Commit 17 — locked default weights for <see cref="MultiObjectiveScore.Weighted"/>.
///
/// <para>
/// <b>Lock</b>: <see cref="Default"/> values are pinned by
/// <c>MultiObjectiveWeightsTests.Default_Weights_Are_Locked</c>. Any change
/// must update that test in the same commit (§K rule #5 governance).
/// </para>
/// </summary>
public sealed record MultiObjectiveWeights(
    double AudienceFit,
    double IntentFit,
    double MemoryClosure,
    double NarrativeConsistency,
    double CharacterArcCompleteness)
{
    /// <summary>Locked default weights. Sum to 1.0.</summary>
    public static readonly MultiObjectiveWeights Default = new(
        AudienceFit:              0.25,
        IntentFit:                0.25,
        MemoryClosure:            0.20,
        NarrativeConsistency:     0.15,
        CharacterArcCompleteness: 0.15);

    public static MultiObjectiveWeights Create(
        double audienceFit, double intentFit, double memoryClosure,
        double narrativeConsistency, double characterArcCompleteness)
    {
        Require(audienceFit,              nameof(audienceFit));
        Require(intentFit,                nameof(intentFit));
        Require(memoryClosure,            nameof(memoryClosure));
        Require(narrativeConsistency,     nameof(narrativeConsistency));
        Require(characterArcCompleteness, nameof(characterArcCompleteness));
        return new MultiObjectiveWeights(audienceFit, intentFit, memoryClosure, narrativeConsistency, characterArcCompleteness);
    }

    public double Sum() =>
        AudienceFit + IntentFit + MemoryClosure + NarrativeConsistency + CharacterArcCompleteness;

    private static void Require(double v, string n)
    {
        if (double.IsNaN(v) || v < 0.0 || v > 1.0)
            throw new ArgumentOutOfRangeException(n, v, $"{n} must be in [0, 1].");
    }
}
