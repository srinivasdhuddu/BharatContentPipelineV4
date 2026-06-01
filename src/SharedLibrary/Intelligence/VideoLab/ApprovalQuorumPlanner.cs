// ============================================================================
// ApprovalQuorumPlanner — Innovation 5.9an
// ============================================================================
// 62ND FUSION. The APPROVAL-QUORUM axis. Given a set of approvers,
// each with a non-negative integer voting weight and an Approve flag,
// and a quorum threshold ratio t ∈ (0..1], compute totalWeight,
// approvedWeight, the requiredWeight = ceil(t * totalWeight), and
// whether the quorum is met.
//
// Pure: no I/O, no clock, no DI.
//
// Discipline: §I-2 pure projection · §I-3 math visible · §K rule #5.
// ============================================================================

using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record Approver(string ApproverId, int Weight, bool Approved)
{
    public int Weight { get; init; } = Weight >= 0
        ? Weight : throw new ArgumentOutOfRangeException(nameof(Weight));
}

public sealed record ApprovalQuorumReport(
    int ApproverCount,
    long TotalWeight,
    long ApprovedWeight,
    long RequiredWeight,
    double QuorumThreshold,
    bool QuorumMet,
    IReadOnlyList<string> ApprovedBy,
    IReadOnlyList<string> WaitingOn,
    string Reason);

public static class ApprovalQuorumPlanner
{
    private const string Ns = "VL.cog.quorum";

    public static ApprovalQuorumReport Plan(IReadOnlyList<Approver> approvers, double quorumThreshold)
    {
        ArgumentNullException.ThrowIfNull(approvers);
        if (!(quorumThreshold > 0 && quorumThreshold <= 1))
            throw new ArgumentOutOfRangeException(nameof(quorumThreshold));

        long total = 0, approved = 0;
        var approvedBy = new List<string>();
        var waitingOn = new List<string>();

        foreach (var a in approvers)
        {
            if (a is null) throw new ArgumentException("Approver is null.", nameof(approvers));
            total += a.Weight;
            if (a.Approved)
            {
                approved += a.Weight;
                approvedBy.Add(a.ApproverId ?? string.Empty);
            }
            else
            {
                waitingOn.Add(a.ApproverId ?? string.Empty);
            }
        }

        long required = (long)Math.Ceiling(quorumThreshold * total);
        bool met = total > 0 && approved >= required;

        approvedBy.Sort(StringComparer.Ordinal);
        waitingOn.Sort(StringComparer.Ordinal);

        return new ApprovalQuorumReport(
            ApproverCount: approvers.Count,
            TotalWeight: total,
            ApprovedWeight: approved,
            RequiredWeight: required,
            QuorumThreshold: quorumThreshold,
            QuorumMet: met,
            ApprovedBy: approvedBy,
            WaitingOn: waitingOn,
            Reason: $"{Ns}: {approved}/{total} weight (need {required}); threshold={quorumThreshold:0.000}; met={met}.");
    }
}
