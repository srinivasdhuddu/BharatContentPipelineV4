// ============================================================================
// PolicyRollbackRecommender — Innovation 5.9d
// ============================================================================
// TWENTY-SIXTH FUSION. The ROLLBACK axis. The first lab primitive that
// PROPOSES UNDOING a recent decision. Reads the policy ledger and the
// current rollout risk verdict and decides:
//
//   Safe    → NoAction (we're fine; keep the current policy)
//   Caution → SoftReview (operator should look, but no concrete rollback)
//   Risky   → RollBackTo a prior snapshot (the most recent N-th-back policy)
//
// The "target index" addresses snapshots in chronological order:
//   index 0          = the BasePolicy of the first apply
//   index ledger.Count = the MutatedPolicy of the last apply (current)
// We roll back by RollbackDepth steps from the current end, clamped to 0.
//
// Pure: no clock, no I/O. Stateless. Deterministic.
// ============================================================================

using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.VideoLab;

public enum RollbackAction { NoAction = 0, SoftReview = 1, RollBackTo = 2 }

public sealed record PolicyRollbackPolicy(int RollbackDepth = 1)
{
    public static PolicyRollbackPolicy Default { get; } = new();

    public int RollbackDepth { get; init; } = RollbackDepth >= 1
        ? RollbackDepth
        : throw new ArgumentOutOfRangeException(nameof(RollbackDepth));
}

public sealed record PolicyRollbackReport(
    RollbackAction Action,
    int? TargetSnapshotIndex,
    ClusterAwareBudgetPolicy? TargetPolicy,
    string Rationale,
    string Reason,
    PolicyRollbackPolicy AppliedPolicy);

public static class PolicyRollbackRecommender
{
    private const string Ns = "VL.cog.rollback";

    public static PolicyRollbackReport Recommend(
        IReadOnlyList<PolicyMutationApplyReport> ledger,
        RolloutRiskReport currentRisk,
        PolicyRollbackPolicy? policy = null)
    {
        if (ledger is null) throw new ArgumentNullException(nameof(ledger));
        if (currentRisk is null) throw new ArgumentNullException(nameof(currentRisk));
        policy ??= PolicyRollbackPolicy.Default;

        if (currentRisk.Verdict == RolloutRisk.Safe)
        {
            return new PolicyRollbackReport(
                Action:              RollbackAction.NoAction,
                TargetSnapshotIndex: null, TargetPolicy: null,
                Rationale:           "verdict=Safe; keep current policy",
                Reason:              $"{Ns} action=NoAction",
                AppliedPolicy:       policy);
        }

        if (currentRisk.Verdict == RolloutRisk.Caution)
        {
            return new PolicyRollbackReport(
                Action:              RollbackAction.SoftReview,
                TargetSnapshotIndex: null, TargetPolicy: null,
                Rationale:           "verdict=Caution; operator review without rollback",
                Reason:              $"{Ns} action=SoftReview",
                AppliedPolicy:       policy);
        }

        // Risky: try to roll back.
        if (ledger.Count == 0)
        {
            return new PolicyRollbackReport(
                Action:              RollbackAction.SoftReview,
                TargetSnapshotIndex: null, TargetPolicy: null,
                Rationale:           "verdict=Risky but ledger is empty; nothing to roll back to",
                Reason:              $"{Ns} action=SoftReview empty-ledger",
                AppliedPolicy:       policy);
        }

        // Snapshots: [BasePolicy[0], MutatedPolicy[0], MutatedPolicy[1], ..., MutatedPolicy[n-1]]
        int snapshotCount = ledger.Count + 1;
        int currentIndex  = snapshotCount - 1;
        int targetIndex   = Math.Max(0, currentIndex - policy.RollbackDepth);

        ClusterAwareBudgetPolicy targetPolicy = targetIndex == 0
            ? ledger[0].BasePolicy
            : ledger[targetIndex - 1].MutatedPolicy;

        return new PolicyRollbackReport(
            Action:              RollbackAction.RollBackTo,
            TargetSnapshotIndex: targetIndex,
            TargetPolicy:        targetPolicy,
            Rationale:           $"verdict=Risky; rolling back {currentIndex - targetIndex} step(s) to snapshot {targetIndex}",
            Reason:              $"{Ns} action=RollBackTo target={targetIndex} depth={policy.RollbackDepth}",
            AppliedPolicy:       policy);
    }
}
