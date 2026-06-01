using System;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class PolicyRollbackRecommenderTests
{
    private static PolicyMutationApplyReport Apply(ClusterAwareBudgetPolicy bef, ClusterAwareBudgetPolicy aft)
        => new(BasePolicy: bef, MutatedPolicy: aft,
            AppliedMutations: Array.Empty<AppliedMutation>(),
            AppliedCount: 0, SkippedCount: 0,
            Reason: "t", AppliedPolicy: PolicyMutationApplyPolicy.Default);

    private static RolloutRiskReport Risk(RolloutRisk verdict)
        => new(Verdict: verdict,
            Findings: Array.Empty<RolloutRiskFinding>(),
            RiskyCount: verdict == RolloutRisk.Risky ? 1 : 0,
            CautionCount: verdict == RolloutRisk.Caution ? 1 : 0,
            Reason: "t", AppliedPolicy: RolloutRiskPolicy.Default);

    [Fact]
    public void Null_inputs_throw()
    {
        Assert.Throws<ArgumentNullException>(() =>
            PolicyRollbackRecommender.Recommend(null!, Risk(RolloutRisk.Safe)));
        Assert.Throws<ArgumentNullException>(() =>
            PolicyRollbackRecommender.Recommend(Array.Empty<PolicyMutationApplyReport>(), null!));
    }

    [Fact]
    public void Policy_validates_depth()
        => Assert.Throws<ArgumentOutOfRangeException>(() => new PolicyRollbackPolicy(RollbackDepth: 0));

    [Fact]
    public void Safe_verdict_yields_NoAction()
    {
        var r = PolicyRollbackRecommender.Recommend(
            Array.Empty<PolicyMutationApplyReport>(), Risk(RolloutRisk.Safe));
        Assert.Equal(RollbackAction.NoAction, r.Action);
        Assert.Null(r.TargetSnapshotIndex);
        Assert.Null(r.TargetPolicy);
    }

    [Fact]
    public void Caution_verdict_yields_SoftReview()
    {
        var r = PolicyRollbackRecommender.Recommend(
            Array.Empty<PolicyMutationApplyReport>(), Risk(RolloutRisk.Caution));
        Assert.Equal(RollbackAction.SoftReview, r.Action);
        Assert.Null(r.TargetSnapshotIndex);
    }

    [Fact]
    public void Risky_with_empty_ledger_falls_back_to_SoftReview()
    {
        var r = PolicyRollbackRecommender.Recommend(
            Array.Empty<PolicyMutationApplyReport>(), Risk(RolloutRisk.Risky));
        Assert.Equal(RollbackAction.SoftReview, r.Action);
        Assert.Contains("empty", r.Rationale, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Risky_with_history_rolls_back_one_step_by_default()
    {
        var p0 = new ClusterAwareBudgetPolicy(BudgetMs: 100_000);
        var p1 = p0 with { BudgetMs = 200_000 };
        var p2 = p1 with { BudgetMs = 300_000 };
        var ledger = new[] { Apply(p0, p1), Apply(p1, p2) };
        // Snapshots: [p0, p1, p2]. Current=2. Default depth=1 → target=1 → p1.
        var r = PolicyRollbackRecommender.Recommend(ledger, Risk(RolloutRisk.Risky));
        Assert.Equal(RollbackAction.RollBackTo, r.Action);
        Assert.Equal(1, r.TargetSnapshotIndex);
        Assert.Equal(200_000, r.TargetPolicy!.BudgetMs);
    }

    [Fact]
    public void Risky_with_deep_rollback_clamps_to_zero()
    {
        var p0 = new ClusterAwareBudgetPolicy(BudgetMs: 100_000);
        var p1 = p0 with { BudgetMs = 200_000 };
        var ledger = new[] { Apply(p0, p1) };
        // Snapshots: [p0, p1]. Depth=10 → target=0 → p0 (BasePolicy).
        var r = PolicyRollbackRecommender.Recommend(ledger, Risk(RolloutRisk.Risky),
            new PolicyRollbackPolicy(RollbackDepth: 10));
        Assert.Equal(RollbackAction.RollBackTo, r.Action);
        Assert.Equal(0, r.TargetSnapshotIndex);
        Assert.Equal(100_000, r.TargetPolicy!.BudgetMs);
    }

    [Fact]
    public void AppliedPolicy_default_reference_equal()
    {
        var r = PolicyRollbackRecommender.Recommend(
            Array.Empty<PolicyMutationApplyReport>(), Risk(RolloutRisk.Safe));
        Assert.Same(PolicyRollbackPolicy.Default, r.AppliedPolicy);
    }

    [Fact]
    public void Reason_carries_namespace()
    {
        var r = PolicyRollbackRecommender.Recommend(
            Array.Empty<PolicyMutationApplyReport>(), Risk(RolloutRisk.Safe));
        Assert.Contains("VL.cog.rollback", r.Reason);
    }

    [Fact]
    public void Determinism()
    {
        var p0 = new ClusterAwareBudgetPolicy(BudgetMs: 100_000);
        var p1 = p0 with { BudgetMs = 200_000 };
        var ledger = new[] { Apply(p0, p1) };
        var a = PolicyRollbackRecommender.Recommend(ledger, Risk(RolloutRisk.Risky));
        var b = PolicyRollbackRecommender.Recommend(ledger, Risk(RolloutRisk.Risky));
        Assert.Equal(a.Action, b.Action);
        Assert.Equal(a.TargetSnapshotIndex, b.TargetSnapshotIndex);
    }
}
