using System;
using System.Linq;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class StragglerDetectorTests
{
    private static readonly DateTimeOffset Now = new(2026, 5, 4, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Null_input_throws()
        => Assert.Throws<ArgumentNullException>(() => StragglerDetector.Detect(null!, Now));

    [Fact]
    public void Policy_validates_positive_threshold()
        => Assert.Throws<ArgumentOutOfRangeException>(() => new StragglerPolicy(TimeSpan.Zero));

    [Fact]
    public void Empty_yields_zero_findings()
    {
        var r = StragglerDetector.Detect(Array.Empty<NodeHeartbeat>(), Now);
        Assert.Empty(r.Findings);
        Assert.Equal(0, r.StragglerCount);
        Assert.Equal(0, r.HealthyCount);
    }

    [Fact]
    public void Recent_heartbeat_is_healthy()
    {
        var r = StragglerDetector.Detect(new[] {
            new NodeHeartbeat("a", Now - TimeSpan.FromMinutes(1)),
        }, Now);
        Assert.False(r.Findings[0].IsStraggler);
        Assert.Equal(1, r.HealthyCount);
    }

    [Fact]
    public void Old_heartbeat_is_straggler()
    {
        var r = StragglerDetector.Detect(new[] {
            new NodeHeartbeat("a", Now - TimeSpan.FromHours(1)),
        }, Now);
        Assert.True(r.Findings[0].IsStraggler);
        Assert.Equal(1, r.StragglerCount);
    }

    [Fact]
    public void Future_heartbeat_treated_as_healthy()
    {
        var r = StragglerDetector.Detect(new[] {
            new NodeHeartbeat("a", Now + TimeSpan.FromMinutes(2)),
        }, Now);
        Assert.False(r.Findings[0].IsStraggler);
    }

    [Fact]
    public void Mixed_population_counts_correctly()
    {
        var r = StragglerDetector.Detect(new[] {
            new NodeHeartbeat("a", Now - TimeSpan.FromMinutes(1)),  // healthy
            new NodeHeartbeat("b", Now - TimeSpan.FromHours(1)),    // straggler
            new NodeHeartbeat("c", Now - TimeSpan.FromMinutes(2)),  // healthy
        }, Now);
        Assert.Equal(1, r.StragglerCount);
        Assert.Equal(2, r.HealthyCount);
    }

    [Fact]
    public void Custom_policy_threshold_applied()
    {
        var r = StragglerDetector.Detect(new[] {
            new NodeHeartbeat("a", Now - TimeSpan.FromMinutes(10)),
        }, Now, new StragglerPolicy(TimeSpan.FromMinutes(15)));
        Assert.False(r.Findings[0].IsStraggler);  // 10min < 15min cap
    }

    [Fact]
    public void AppliedPolicy_default_reference_equal()
    {
        var r = StragglerDetector.Detect(Array.Empty<NodeHeartbeat>(), Now);
        Assert.Same(StragglerPolicy.Default, r.AppliedPolicy);
    }

    [Fact]
    public void Reason_carries_namespace()
    {
        var r = StragglerDetector.Detect(Array.Empty<NodeHeartbeat>(), Now);
        Assert.Contains("VL.cog.heartbeat", r.Reason);
    }

    [Fact]
    public void Determinism()
    {
        var input = new[] { new NodeHeartbeat("a", Now - TimeSpan.FromMinutes(1)) };
        var a = StragglerDetector.Detect(input, Now);
        var b = StragglerDetector.Detect(input, Now);
        Assert.Equal(a.StragglerCount, b.StragglerCount);
    }
}
