// ============================================================================
// BlameAssigner — Innovation 5.9p
// ============================================================================
// 38TH FUSION. The CAUSAL ASSIGNMENT axis. Given a failure with several
// candidate causes — each carrying a prior likelihood and a recency
// score in [0, 1] — assign blame as a posterior over the causes via a
// simple Bayesian-flavoured weighted product:
//
//   posterior_i ∝ prior_i * (1 - decay) + recency_i * decay
//   then normalised to sum to 1.
//
// decay ∈ [0, 1] is the operator-tunable trust given to recent evidence
// over historical priors. decay=0 → pure prior; decay=1 → pure recency.
//
// Pure: no I/O, no clock, no DI. Deterministic ordering: posterior desc;
// ties → name asc.
//
// Discipline: §I-2 pure projection · §I-3 math visible · §K rule #5.
// ============================================================================

using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record BlameCandidate(string Name, double Prior, double Recency)
{
    public double Prior { get; init; } = Prior is >= 0 and <= 1
        ? Prior
        : throw new ArgumentOutOfRangeException(nameof(Prior));

    public double Recency { get; init; } = Recency is >= 0 and <= 1
        ? Recency
        : throw new ArgumentOutOfRangeException(nameof(Recency));
}

public sealed record BlameAssignment(string Name, double Posterior);

public sealed record BlameReport(
    IReadOnlyList<BlameAssignment> Assignments,
    string PrimaryBlame,
    double PrimaryConfidence,
    int CandidateCount,
    string Reason);

public static class BlameAssigner
{
    private const string Ns = "VL.cog.blame";

    public static BlameReport Assign(IReadOnlyList<BlameCandidate> candidates, double decay = 0.5)
    {
        ArgumentNullException.ThrowIfNull(candidates);
        if (decay is < 0 or > 1) throw new ArgumentOutOfRangeException(nameof(decay));

        if (candidates.Count == 0)
        {
            return new BlameReport(
                Assignments: Array.Empty<BlameAssignment>(),
                PrimaryBlame: string.Empty,
                PrimaryConfidence: 0,
                CandidateCount: 0,
                Reason: $"{Ns}: no candidates.");
        }

        var weights = new List<(string Name, double Raw)>(candidates.Count);
        double sum = 0;
        foreach (var c in candidates)
        {
            if (c is null) throw new ArgumentException("Candidate is null.", nameof(candidates));
            var raw = c.Prior * (1.0 - decay) + c.Recency * decay;
            sum += raw;
            weights.Add((c.Name ?? string.Empty, raw));
        }

        var assignments = weights
            .Select(w => new BlameAssignment(
                w.Name,
                Posterior: sum > 0 ? w.Raw / sum : 0))
            .OrderByDescending(a => a.Posterior)
            .ThenBy(a => a.Name, StringComparer.Ordinal)
            .ToArray();

        var primary = assignments[0];
        return new BlameReport(
            Assignments: assignments,
            PrimaryBlame: primary.Name,
            PrimaryConfidence: primary.Posterior,
            CandidateCount: assignments.Length,
            Reason: $"{Ns}: primary='{primary.Name}' @ {primary.Posterior:0.000} (decay={decay:0.00}).");
    }
}
