using System;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class NodeQuarantineRecommenderTests
{
    [Fact]
    public void Null_throws()
        => Assert.Throws<ArgumentNullException>(() => NodeQuarantineRecommender.Recommend(null!));

    [Fact]
    public void Negative_counts_throw()
        => Assert.Throws<ArgumentOutOfRangeException>(() => new NodeHealthSample("x", -1, 1));

    [Fact]
    public void Empty_yields_empty_report()
    {
        var r = NodeQuarantineRecommender.Recommend(Array.Empty<NodeHealthSample>());
        Assert.Empty(r.Rows);
        Assert.Empty(r.QuarantinedNodes);
    }

    [Fact]
    public void Bad_node_quarantined()
    {
        // 5 jobs, 3 failures = 0.6 rate >= 0.25 threshold.
        var r = NodeQuarantineRecommender.Recommend(new[]
        {
            new NodeHealthSample("good", 0, 100),
            new NodeHealthSample("bad",  3,   5),
        });
        Assert.Contains("bad", r.QuarantinedNodes);
        Assert.DoesNotContain("good", r.QuarantinedNodes);
    }

    [Fact]
    public void Tiny_sample_not_quarantined()
    {
        // 1 failure / 1 job = 100% rate but sample below MinSampleSize=5.
        var r = NodeQuarantineRecommender.Recommend(new[]
        {
            new NodeHealthSample("tiny", 1, 1),
        });
        Assert.Empty(r.QuarantinedNodes);
    }

    [Fact]
    public void Default_policy_used_when_null()
    {
        var r = NodeQuarantineRecommender.Recommend(Array.Empty<NodeHealthSample>());
        Assert.Same(QuarantinePolicy.Default, r.AppliedPolicy);
    }

    [Fact]
    public void Reason_carries_namespace()
    {
        var r = NodeQuarantineRecommender.Recommend(Array.Empty<NodeHealthSample>());
        Assert.Contains("VL.cog.quarantine", r.Reason);
    }

    [Fact]
    public void Determinism()
    {
        var input = new[] { new NodeHealthSample("a", 1, 10), new NodeHealthSample("b", 5, 10) };
        var a = NodeQuarantineRecommender.Recommend(input);
        var b = NodeQuarantineRecommender.Recommend(input);
        Assert.Equal(a.QuarantinedNodes.Count, b.QuarantinedNodes.Count);
    }
}
