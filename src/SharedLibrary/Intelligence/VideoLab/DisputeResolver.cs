// ============================================================================
// DisputeResolver — Innovation 5.9bj
// ============================================================================
// 84TH FUSION. The DISPUTE axis. Given a set of weighted opinions over
// a numeric quantity (e.g. estimated cost, score), with optional
// abstentions, project the weighted-median resolved value.
//
// Algorithm:
//   1. Discard abstentions (HasOpinion=false). Remaining must have
//      Weight > 0; total weight > 0.
//   2. Sort by Value asc; cumulative weight cw_i. Resolved value is
//      the smallest value v_i such that cw_i ≥ totalWeight / 2.
//   3. Dispersion = max - min over participating values.
//
// Reports: resolved value, dispersion, participant count, abstain count.
//
// Pure: no I/O, no clock, no DI.
//
// Discipline: §I-2 pure projection · §I-3 math visible · §K rule #5.
// ============================================================================

using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record Opinion(string Voter, double Value, double Weight, bool HasOpinion)
{
    public string Voter { get; } = string.IsNullOrWhiteSpace(Voter)
        ? throw new ArgumentException("Voter required.", nameof(Voter))
        : Voter;
    public double Weight { get; } = Weight < 0
        ? throw new ArgumentOutOfRangeException(nameof(Weight), "Weight must be >= 0.")
        : Weight;
}

public sealed record DisputeReport(
    int VoterCount,
    int ParticipantCount,
    int AbstainCount,
    double TotalWeight,
    double ResolvedValue,
    double Dispersion,
    bool Resolved,
    string Reason);

public static class DisputeResolver
{
    private const string Ns = "VL.cog.dispute";

    public static DisputeReport Resolve(IEnumerable<Opinion> opinions)
    {
        ArgumentNullException.ThrowIfNull(opinions);
        var arr = opinions.ToArray();

        var participating = arr.Where(o => o.HasOpinion && o.Weight > 0).ToArray();
        int abstain = arr.Length - participating.Length;
        double totalW = participating.Sum(o => o.Weight);

        if (participating.Length == 0 || totalW <= 0)
        {
            return new DisputeReport(arr.Length, 0, abstain, 0, 0, 0, false,
                $"{Ns}: no eligible opinions (voters={arr.Length}, abstain={abstain}); unresolved.");
        }

        var sorted = participating.OrderBy(o => o.Value).ThenBy(o => o.Voter, StringComparer.Ordinal).ToArray();
        double half = totalW / 2.0;
        double cw = 0;
        double resolved = sorted[^1].Value;
        foreach (var o in sorted)
        {
            cw += o.Weight;
            if (cw >= half)
            {
                resolved = o.Value;
                break;
            }
        }

        double dispersion = sorted[^1].Value - sorted[0].Value;
        string reason = $"{Ns}: weighted median over {participating.Length} participant(s) (totalWeight={totalW:F3}); resolved={resolved:F3}, dispersion={dispersion:F3}, abstain={abstain}.";
        return new DisputeReport(arr.Length, participating.Length, abstain, totalW, resolved, dispersion, true, reason);
    }
}
