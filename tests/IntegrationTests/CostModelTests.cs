using System;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class CostModelTests
{
    [Fact]
    public void Null_throws()
        => Assert.Throws<ArgumentNullException>(() => CostModel.Estimate(null!));

    [Fact]
    public void Negative_inputs_throw()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => CostModel.Estimate(new JobCostInputs(-1, 0)));
        Assert.Throws<ArgumentOutOfRangeException>(() => CostModel.Estimate(new JobCostInputs(0, -1)));
    }

    [Fact]
    public void Linear_cost_components()
    {
        var r = CostModel.Estimate(new JobCostInputs(AssetCount: 3, DurationSeconds: 10),
            new CostModelPolicy(BaseCostMs: 1000, PerAssetCostMs: 200, PerSecondCostMs: 50));
        Assert.Equal(1000, r.BaseComponentMs);
        Assert.Equal(600, r.AssetComponentMs);
        Assert.Equal(500, r.DurationComponentMs);
        Assert.Equal(2100, r.EstimatedCostMs);
    }

    [Fact]
    public void Default_policy_used_when_null()
    {
        var r = CostModel.Estimate(new JobCostInputs(0, 0));
        Assert.Same(CostModelPolicy.Default, r.AppliedPolicy);
    }

    [Fact]
    public void Reason_carries_namespace()
    {
        var r = CostModel.Estimate(new JobCostInputs(1, 1));
        Assert.Contains("VL.cog.cost-model", r.Reason);
    }

    [Fact]
    public void Determinism()
    {
        var a = CostModel.Estimate(new JobCostInputs(2, 5));
        var b = CostModel.Estimate(new JobCostInputs(2, 5));
        Assert.Equal(a.EstimatedCostMs, b.EstimatedCostMs);
    }
}
