using System;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class RedundancyAuditorTests
{
    [Fact]
    public void Audit_Null_Throws() =>
        Assert.Throws<ArgumentNullException>(() => RedundancyAuditor.Audit(null!, 1));

    [Fact]
    public void Audit_BadDemand_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => RedundancyAuditor.Audit(new[] { new RedundancyComponent("a", 1, true) }, -1));

    [Fact]
    public void Audit_BadMaxK_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => RedundancyAuditor.Audit(new[] { new RedundancyComponent("a", 1, true) }, 0, -1));

    [Fact]
    public void Component_NegCapacity_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new RedundancyComponent("a", -1, true));

    [Fact]
    public void Audit_HeadroomComputed()
    {
        var report = RedundancyAuditor.Audit(new[]
        {
            new RedundancyComponent("a", 10, true),
            new RedundancyComponent("b", 10, true),
            new RedundancyComponent("c", 5, false),
        }, demand: 8);
        Assert.Equal(20, report.TotalActiveCapacity, 5);
        Assert.Equal(12, report.Headroom, 5);
    }

    [Fact]
    public void Audit_NK_Survival()
    {
        // 3 active 10-capacity components, demand 15
        var report = RedundancyAuditor.Audit(new[]
        {
            new RedundancyComponent("a", 10, true),
            new RedundancyComponent("b", 10, true),
            new RedundancyComponent("c", 10, true),
        }, demand: 15, maxK: 3);
        // k=0: 30 ok, k=1: 20 ok, k=2: 10 fail → max=1
        Assert.Equal(1, report.MaxSurvivableK);
    }

    [Fact]
    public void Audit_NoSurvival_WhenDemandExceedsCapacity()
    {
        var report = RedundancyAuditor.Audit(new[]
        {
            new RedundancyComponent("a", 1, true),
        }, demand: 5);
        Assert.Equal(-1, report.MaxSurvivableK);
    }

    [Fact]
    public void Audit_AllSurviveAtMaxK()
    {
        var report = RedundancyAuditor.Audit(new[]
        {
            new RedundancyComponent("a", 100, true),
            new RedundancyComponent("b", 100, true),
        }, demand: 0, maxK: 2);
        Assert.Equal(2, report.MaxSurvivableK);
    }

    [Fact]
    public void Audit_DroppedCapacityCumulative()
    {
        var report = RedundancyAuditor.Audit(new[]
        {
            new RedundancyComponent("big", 10, true),
            new RedundancyComponent("mid", 5, true),
        }, demand: 0, maxK: 2);
        Assert.Equal(0, report.Rows[0].DroppedCapacity, 5);
        Assert.Equal(10, report.Rows[1].DroppedCapacity, 5);
        Assert.Equal(15, report.Rows[2].DroppedCapacity, 5);
    }

    [Fact]
    public void Audit_InactiveExcluded()
    {
        var report = RedundancyAuditor.Audit(new[]
        {
            new RedundancyComponent("a", 100, false),
            new RedundancyComponent("b", 5, true),
        }, demand: 1);
        Assert.Equal(1, report.ActiveCount);
        Assert.Equal(5, report.TotalActiveCapacity, 5);
    }
}
