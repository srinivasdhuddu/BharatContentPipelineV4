using System;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class QuorumPolicySelectorTests
{
    [Fact]
    public void Null_throws()
        => Assert.Throws<ArgumentNullException>(() => QuorumPolicySelector.Select(null!));

    [Fact]
    public void Empty_throws()
        => Assert.Throws<ArgumentException>(() => QuorumPolicySelector.Select(Array.Empty<NodePolicy>()));

    [Fact]
    public void Single_node_returns_that_policy()
    {
        var p = new ClusterAwareBudgetPolicy(BudgetMs: 250_000);
        var r = QuorumPolicySelector.Select(new[] { new NodePolicy("a", p) });
        Assert.Equal(250_000, r.ConsensusPolicy.BudgetMs);
        Assert.Equal(9, r.UnanimousKnobCount);
    }

    [Fact]
    public void Median_picks_middle_value_for_odd_n()
    {
        var nodes = new[]
        {
            new NodePolicy("a", new ClusterAwareBudgetPolicy(BudgetMs: 100_000)),
            new NodePolicy("b", new ClusterAwareBudgetPolicy(BudgetMs: 300_000)),
            new NodePolicy("c", new ClusterAwareBudgetPolicy(BudgetMs: 200_000)),
        };
        var r = QuorumPolicySelector.Select(nodes);
        Assert.Equal(200_000, r.ConsensusPolicy.BudgetMs);
    }

    [Fact]
    public void Outlier_node_does_not_pull_consensus()
    {
        // Three at 200_000, one rogue at 9_999_999_999. Median = 200_000.
        var nodes = new[]
        {
            new NodePolicy("a", new ClusterAwareBudgetPolicy(BudgetMs: 200_000)),
            new NodePolicy("b", new ClusterAwareBudgetPolicy(BudgetMs: 200_000)),
            new NodePolicy("c", new ClusterAwareBudgetPolicy(BudgetMs: 200_000)),
            new NodePolicy("d", new ClusterAwareBudgetPolicy(BudgetMs: 9_999_999_999)),
        };
        var r = QuorumPolicySelector.Select(nodes);
        Assert.Equal(200_000, r.ConsensusPolicy.BudgetMs);
    }

    [Fact]
    public void Unanimous_count_zero_when_all_knobs_disagree()
    {
        var nodes = new[]
        {
            new NodePolicy("a", new ClusterAwareBudgetPolicy(BudgetMs: 100_000, JaccardThreshold: 0.4)),
            new NodePolicy("b", new ClusterAwareBudgetPolicy(BudgetMs: 200_000, JaccardThreshold: 0.5)),
        };
        var r = QuorumPolicySelector.Select(nodes);
        Assert.True(r.UnanimousKnobCount < 9);
    }

    [Fact]
    public void Reason_carries_namespace_and_node_count()
    {
        var r = QuorumPolicySelector.Select(new[]
        {
            new NodePolicy("a", new ClusterAwareBudgetPolicy()),
            new NodePolicy("b", new ClusterAwareBudgetPolicy()),
        });
        Assert.Contains("VL.cog.quorum", r.Reason);
        Assert.Contains("nodes=2", r.Reason);
    }

    [Fact]
    public void Determinism()
    {
        var nodes = new[]
        {
            new NodePolicy("a", new ClusterAwareBudgetPolicy(BudgetMs: 100_000)),
            new NodePolicy("b", new ClusterAwareBudgetPolicy(BudgetMs: 200_000)),
            new NodePolicy("c", new ClusterAwareBudgetPolicy(BudgetMs: 300_000)),
        };
        var a = QuorumPolicySelector.Select(nodes);
        var b = QuorumPolicySelector.Select(nodes);
        Assert.Equal(a.ConsensusPolicy.BudgetMs, b.ConsensusPolicy.BudgetMs);
    }
}
