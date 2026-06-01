// ============================================================================
// RecoveryStepPlanner — Innovation 5.9w
// ============================================================================
// 45TH FUSION. The RECOVERY-PLAN axis. Given a list of named recovery
// steps with a difficulty (1=easy..5=hard) and an estimated impact in
// [0..1], produce an ordered playbook that maximises early impact while
// preferring easier steps when impact ties — i.e. the safe-quick-wins
// first ordering.
//
// Score = impact / max(1, difficulty).
// Order: score desc; ties → impact desc; ties → name ordinal asc.
//
// Pure: no I/O, no clock, no DI.
//
// Discipline: §I-2 pure projection · §I-3 math visible · §K rule #5.
// ============================================================================

using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record RecoveryStep(string Name, int Difficulty, double Impact)
{
    public int Difficulty { get; init; } = Difficulty is >= 1 and <= 5
        ? Difficulty
        : throw new ArgumentOutOfRangeException(nameof(Difficulty));

    public double Impact { get; init; } = Impact is >= 0 and <= 1
        ? Impact
        : throw new ArgumentOutOfRangeException(nameof(Impact));
}

public sealed record RecoveryStepRow(
    string Name,
    int Difficulty,
    double Impact,
    double Score,
    int Rank);

public sealed record RecoveryPlanReport(
    IReadOnlyList<RecoveryStepRow> Plan,
    int StepCount,
    double CumulativeImpact,
    string Reason);

public static class RecoveryStepPlanner
{
    private const string Ns = "VL.cog.recovery";

    public static RecoveryPlanReport Plan(IReadOnlyList<RecoveryStep> steps)
    {
        ArgumentNullException.ThrowIfNull(steps);
        if (steps.Count == 0)
        {
            return new RecoveryPlanReport(
                Plan: Array.Empty<RecoveryStepRow>(),
                StepCount: 0,
                CumulativeImpact: 0,
                Reason: $"{Ns}: empty input.");
        }

        foreach (var s in steps)
            if (s is null) throw new ArgumentException("Step is null.", nameof(steps));

        var ordered = steps
            .Select(s => new
            {
                s.Name,
                s.Difficulty,
                s.Impact,
                Score = s.Impact / Math.Max(1, s.Difficulty)
            })
            .OrderByDescending(x => x.Score)
            .ThenByDescending(x => x.Impact)
            .ThenBy(x => x.Name, StringComparer.Ordinal)
            .Select((x, idx) => new RecoveryStepRow(
                x.Name ?? string.Empty, x.Difficulty, x.Impact, x.Score, idx))
            .ToArray();

        double cumulative = 0;
        foreach (var r in ordered) cumulative += r.Impact;
        if (cumulative > 1.0) cumulative = 1.0;

        return new RecoveryPlanReport(
            Plan: ordered,
            StepCount: ordered.Length,
            CumulativeImpact: cumulative,
            Reason: $"{Ns}: planned {ordered.Length} step(s); cumulative impact={cumulative:0.000}.");
    }
}
