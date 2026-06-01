using System;
using System.Linq;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class PolicySnapshotDiffTests
{
    [Fact]
    public void Null_inputs_throw()
    {
        Assert.Throws<ArgumentNullException>(() => PolicySnapshotDiff.Diff(null!, new ClusterAwareBudgetPolicy()));
        Assert.Throws<ArgumentNullException>(() => PolicySnapshotDiff.Diff(new ClusterAwareBudgetPolicy(), null!));
    }

    [Fact]
    public void Identical_policies_yield_zero_changed()
    {
        var p = new ClusterAwareBudgetPolicy();
        var r = PolicySnapshotDiff.Diff(p, p);
        Assert.Equal(0, r.ChangedKnobCount);
        Assert.True(r.UnchangedKnobCount > 0);
        Assert.All(r.KnobDeltas, d => Assert.False(d.Changed));
    }

    [Fact]
    public void Single_knob_change_detected()
    {
        var before = new ClusterAwareBudgetPolicy(BudgetMs: 1_000_000);
        var after = before with { BudgetMs = 1_200_000 };
        var r = PolicySnapshotDiff.Diff(before, after);
        Assert.Equal(1, r.ChangedKnobCount);
        var row = r.KnobDeltas.First(d => d.Knob == "BudgetMs");
        Assert.Equal(200_000, row.AbsoluteDelta);
        Assert.Equal(0.20, row.RelativeDelta, precision: 5);
    }

    [Fact]
    public void Relative_delta_is_zero_when_before_is_zero()
    {
        var before = new ClusterAwareBudgetPolicy(PadCoefficient: 0.0);
        var after = before with { PadCoefficient = 0.5 };
        var r = PolicySnapshotDiff.Diff(before, after);
        var row = r.KnobDeltas.First(d => d.Knob == "PadCoefficient");
        Assert.Equal(0.0, row.RelativeDelta);
        Assert.True(row.Changed);
    }

    [Fact]
    public void All_nine_knobs_present()
    {
        var p = new ClusterAwareBudgetPolicy();
        var r = PolicySnapshotDiff.Diff(p, p);
        Assert.Equal(9, r.KnobDeltas.Count);
    }

    [Fact]
    public void Reason_carries_namespace()
    {
        var p = new ClusterAwareBudgetPolicy();
        var r = PolicySnapshotDiff.Diff(p, p);
        Assert.Contains("VL.cog.diff", r.Reason);
    }

    [Fact]
    public void Determinism()
    {
        var p1 = new ClusterAwareBudgetPolicy(BudgetMs: 1000);
        var p2 = new ClusterAwareBudgetPolicy(BudgetMs: 2000);
        var a = PolicySnapshotDiff.Diff(p1, p2);
        var b = PolicySnapshotDiff.Diff(p1, p2);
        Assert.Equal(a.ChangedKnobCount, b.ChangedKnobCount);
    }
}
