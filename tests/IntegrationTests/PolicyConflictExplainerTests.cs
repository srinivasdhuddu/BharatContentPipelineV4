using System;
using System.Linq;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class PolicyConflictExplainerTests
{
    [Fact]
    public void Null_throws()
        => Assert.Throws<ArgumentNullException>(() => PolicyConflictExplainer.Explain(null!));

    [Fact]
    public void Empty_throws()
        => Assert.Throws<ArgumentException>(() => PolicyConflictExplainer.Explain(Array.Empty<NodePolicy>()));

    [Fact]
    public void Identical_nodes_yield_zero_conflicts()
    {
        var p = new ClusterAwareBudgetPolicy();
        var r = PolicyConflictExplainer.Explain(new[]
        {
            new NodePolicy("a", p),
            new NodePolicy("b", p),
        });
        Assert.Equal(0, r.ConflictingKnobCount);
        Assert.All(r.KnobConflicts, k => Assert.False(k.HasConflict));
    }

    [Fact]
    public void Disagreeing_knob_is_flagged_with_min_max_nodes()
    {
        var nodes = new[]
        {
            new NodePolicy("a", new ClusterAwareBudgetPolicy(BudgetMs: 100_000)),
            new NodePolicy("b", new ClusterAwareBudgetPolicy(BudgetMs: 100_000)),
            new NodePolicy("c", new ClusterAwareBudgetPolicy(BudgetMs: 500_000)),
        };
        var r = PolicyConflictExplainer.Explain(nodes);
        var budget = r.KnobConflicts.Single(k => k.Knob == "BudgetMs");
        Assert.True(budget.HasConflict);
        Assert.Equal(100_000, budget.Min);
        Assert.Equal(500_000, budget.Max);
        Assert.Equal(400_000, budget.Range);
        Assert.Equal(2, budget.DistinctValueCount);
        Assert.Contains("a", budget.NodesAtMin);
        Assert.Contains("b", budget.NodesAtMin);
        Assert.Contains("c", budget.NodesAtMax);
    }

    [Fact]
    public void All_nine_knobs_present_in_output()
    {
        var r = PolicyConflictExplainer.Explain(new[] { new NodePolicy("a", new ClusterAwareBudgetPolicy()) });
        Assert.Equal(9, r.KnobConflicts.Count);
    }

    [Fact]
    public void Reason_carries_namespace()
    {
        var r = PolicyConflictExplainer.Explain(new[] { new NodePolicy("a", new ClusterAwareBudgetPolicy()) });
        Assert.Contains("VL.cog.conflict", r.Reason);
    }

    [Fact]
    public void Determinism()
    {
        var nodes = new[]
        {
            new NodePolicy("a", new ClusterAwareBudgetPolicy(BudgetMs: 100_000)),
            new NodePolicy("b", new ClusterAwareBudgetPolicy(BudgetMs: 500_000)),
        };
        var a = PolicyConflictExplainer.Explain(nodes);
        var b = PolicyConflictExplainer.Explain(nodes);
        Assert.Equal(a.ConflictingKnobCount, b.ConflictingKnobCount);
    }
}
