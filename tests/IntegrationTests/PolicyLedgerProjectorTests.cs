using System;
using System.Collections.Generic;
using System.Linq;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class PolicyLedgerProjectorTests
{
    private static PolicyMutationApplyReport Apply(ClusterAwareBudgetPolicy bef, ClusterAwareBudgetPolicy aft)
        => new(BasePolicy: bef, MutatedPolicy: aft,
            AppliedMutations: Array.Empty<AppliedMutation>(),
            AppliedCount: 0, SkippedCount: 0,
            Reason: "t", AppliedPolicy: PolicyMutationApplyPolicy.Default);

    [Fact]
    public void Null_ledger_throws()
        => Assert.Throws<ArgumentNullException>(() => PolicyLedgerProjector.Project(null!));

    [Fact]
    public void Empty_ledger_yields_empty_traces_with_zero_snapshot_count()
    {
        var r = PolicyLedgerProjector.Project(Array.Empty<PolicyMutationApplyReport>());
        Assert.Equal(0, r.SnapshotCount);
        Assert.Equal(9, r.KnobTraces.Count);
        Assert.All(r.KnobTraces, t => Assert.Empty(t.Steps));
    }

    [Fact]
    public void Single_apply_yields_two_snapshots()
    {
        var p0 = new ClusterAwareBudgetPolicy(BudgetMs: 100_000);
        var p1 = p0 with { BudgetMs = 200_000 };
        var r = PolicyLedgerProjector.Project(new[] { Apply(p0, p1) });
        Assert.Equal(2, r.SnapshotCount);
        var trace = r.KnobTraces.Single(t => t.Knob == "BudgetMs");
        Assert.Equal(2, trace.Steps.Count);
        Assert.Equal(100_000.0, trace.FirstValue);
        Assert.Equal(200_000.0, trace.LastValue);
        Assert.Equal(100_000.0, trace.NetDelta);
        Assert.Equal(100_000.0, trace.Min);
        Assert.Equal(200_000.0, trace.Max);
    }

    [Fact]
    public void Multiple_applies_chain_correctly()
    {
        var a = new ClusterAwareBudgetPolicy(BudgetMs: 100_000);
        var b = a with { BudgetMs = 200_000 };
        var c = b with { BudgetMs = 150_000 };
        var r = PolicyLedgerProjector.Project(new[] { Apply(a, b), Apply(b, c) });
        Assert.Equal(3, r.SnapshotCount);
        var trace = r.KnobTraces.Single(t => t.Knob == "BudgetMs");
        Assert.Equal(new[] { 100_000.0, 200_000.0, 150_000.0 },
            trace.Steps.Select(s => s.Value).ToArray());
    }

    [Fact]
    public void Reason_carries_namespace()
    {
        var r = PolicyLedgerProjector.Project(Array.Empty<PolicyMutationApplyReport>());
        Assert.Contains("VL.cog.time", r.Reason);
    }

    [Fact]
    public void Determinism()
    {
        var p0 = new ClusterAwareBudgetPolicy(BudgetMs: 100_000);
        var p1 = p0 with { BudgetMs = 200_000 };
        var ledger = new[] { Apply(p0, p1) };
        var a = PolicyLedgerProjector.Project(ledger);
        var b = PolicyLedgerProjector.Project(ledger);
        Assert.Equal(a.SnapshotCount, b.SnapshotCount);
    }
}
