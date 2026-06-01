// ============================================================================
// CounterFactualNarrator — Innovation 5.9o
// ============================================================================
// 37TH FUSION. The NARRATIVE axis. Given a baseline value, a mutated
// value, and a list of named feature deltas (delta = mutated - baseline),
// produce a human-readable sentence describing the move and its top
// drivers.
//
// totalDelta = mutated - baseline.
// |delta_i| desc; top up to TopK named in narrative; ties → name asc.
//
// Pure: no I/O, no clock, no DI.
//
// Discipline: §I-2 pure projection · §I-3 math visible · §K rule #5.
// ============================================================================

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record FeatureDelta(string Name, double Baseline, double Mutated)
{
    public double Delta => Mutated - Baseline;
}

public sealed record CounterFactualNarrative(
    double Baseline,
    double Mutated,
    double TotalDelta,
    IReadOnlyList<FeatureDelta> RankedDeltas,
    string Narrative,
    string Reason);

public static class CounterFactualNarrator
{
    private const string Ns = "VL.cog.narrate";
    private const double Eps = 1e-9;

    public static CounterFactualNarrative Narrate(
        double baseline,
        double mutated,
        IReadOnlyList<FeatureDelta> deltas,
        int topK = 3)
    {
        ArgumentNullException.ThrowIfNull(deltas);
        if (topK < 1) throw new ArgumentOutOfRangeException(nameof(topK));

        foreach (var d in deltas)
            if (d is null) throw new ArgumentException("Delta is null.", nameof(deltas));

        var ranked = deltas
            .OrderByDescending(d => Math.Abs(d.Delta))
            .ThenBy(d => d.Name, StringComparer.Ordinal)
            .ToArray();

        var totalDelta = mutated - baseline;
        var direction = totalDelta switch
        {
            > Eps => "improved",
            < -Eps => "regressed",
            _ => "held flat"
        };

        var sb = new StringBuilder();
        sb.Append("Score ").Append(direction).Append(" from ")
          .AppendFormat("{0:0.000}", baseline).Append(" to ")
          .AppendFormat("{0:0.000}", mutated)
          .Append(" (delta ").AppendFormat("{0:+0.000;-0.000;0.000}", totalDelta).Append(").");

        if (ranked.Length > 0)
        {
            sb.Append(" Top drivers:");
            var take = Math.Min(topK, ranked.Length);
            for (int i = 0; i < take; i++)
            {
                var r = ranked[i];
                sb.Append(' ').Append(r.Name).Append(' ')
                  .AppendFormat("{0:+0.000;-0.000;0.000}", r.Delta).Append(';');
            }
        }

        return new CounterFactualNarrative(
            Baseline: baseline,
            Mutated: mutated,
            TotalDelta: totalDelta,
            RankedDeltas: ranked,
            Narrative: sb.ToString(),
            Reason: $"{Ns}: delta={totalDelta:0.000} over {ranked.Length} feature(s).");
    }
}
