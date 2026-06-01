using System;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class RecoveryStepPlannerTests
{
    [Fact]
    public void Null_throws()
        => Assert.Throws<ArgumentNullException>(() => RecoveryStepPlanner.Plan(null!));

    [Fact]
    public void Bad_difficulty_throws()
        => Assert.Throws<ArgumentOutOfRangeException>(() => new RecoveryStep("x", 0, 0.5));

    [Fact]
    public void Bad_impact_throws()
        => Assert.Throws<ArgumentOutOfRangeException>(() => new RecoveryStep("x", 1, 1.5));

    [Fact]
    public void Empty_yields_empty_plan()
    {
        var r = RecoveryStepPlanner.Plan(Array.Empty<RecoveryStep>());
        Assert.Empty(r.Plan);
        Assert.Equal(0, r.CumulativeImpact);
    }

    [Fact]
    public void Highest_score_first()
    {
        // easy big win first; harder small win last.
        var r = RecoveryStepPlanner.Plan(new[]
        {
            new RecoveryStep("hard-small", 5, 0.10),  // 0.02
            new RecoveryStep("easy-big",   1, 0.80),  // 0.80
            new RecoveryStep("medium",     2, 0.40),  // 0.20
        });
        Assert.Equal("easy-big", r.Plan[0].Name);
        Assert.Equal("medium",   r.Plan[1].Name);
        Assert.Equal("hard-small", r.Plan[2].Name);
    }

    [Fact]
    public void Cumulative_impact_clamped_at_one()
    {
        var r = RecoveryStepPlanner.Plan(new[]
        {
            new RecoveryStep("a", 1, 0.6),
            new RecoveryStep("b", 1, 0.6),
        });
        Assert.Equal(1.0, r.CumulativeImpact);
    }

    [Fact]
    public void Ranks_are_dense()
    {
        var r = RecoveryStepPlanner.Plan(new[]
        {
            new RecoveryStep("a", 1, 0.5),
            new RecoveryStep("b", 2, 0.5),
        });
        Assert.Equal(0, r.Plan[0].Rank);
        Assert.Equal(1, r.Plan[1].Rank);
    }

    [Fact]
    public void Reason_carries_namespace()
    {
        var r = RecoveryStepPlanner.Plan(new[] { new RecoveryStep("x", 1, 0.5) });
        Assert.Contains("VL.cog.recovery", r.Reason);
    }

    [Fact]
    public void Determinism()
    {
        var input = new[] { new RecoveryStep("a", 1, 0.5), new RecoveryStep("b", 2, 0.5) };
        var a = RecoveryStepPlanner.Plan(input);
        var b = RecoveryStepPlanner.Plan(input);
        Assert.Equal(a.Plan[0].Name, b.Plan[0].Name);
    }
}
