using System;
using System.Linq;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class ApprovalQuorumPlannerTests
{
    [Fact]
    public void Plan_NullApprovers_Throws() =>
        Assert.Throws<ArgumentNullException>(() => ApprovalQuorumPlanner.Plan(null!, 0.5));

    [Fact]
    public void Plan_InvalidThreshold_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            ApprovalQuorumPlanner.Plan(Array.Empty<Approver>(), 0.0));

    [Fact]
    public void Approver_NegativeWeight_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new Approver("a", -1, false));

    [Fact]
    public void Plan_Empty_NotMet()
    {
        var report = ApprovalQuorumPlanner.Plan(Array.Empty<Approver>(), 0.5);
        Assert.False(report.QuorumMet);
        Assert.Equal(0, report.TotalWeight);
        Assert.Contains("VL.cog.quorum", report.Reason);
    }

    [Fact]
    public void Plan_SimpleMajority_Met()
    {
        var approvers = new[]
        {
            new Approver("alice", 1, true),
            new Approver("bob", 1, true),
            new Approver("carol", 1, false),
        };
        var report = ApprovalQuorumPlanner.Plan(approvers, 0.5);
        Assert.True(report.QuorumMet);
        Assert.Equal(2, report.ApprovedWeight);
        Assert.Equal(2, report.RequiredWeight);
    }

    [Fact]
    public void Plan_NotMet_BelowThreshold()
    {
        var approvers = new[]
        {
            new Approver("a", 1, true),
            new Approver("b", 1, false),
            new Approver("c", 1, false),
        };
        var report = ApprovalQuorumPlanner.Plan(approvers, 0.7);
        Assert.False(report.QuorumMet);
    }

    [Fact]
    public void Plan_WeightedRoles()
    {
        var approvers = new[]
        {
            new Approver("admin", 5, true),
            new Approver("dev1", 1, false),
            new Approver("dev2", 1, false),
        };
        // total=7, threshold=0.5 → required=ceil(3.5)=4, approved=5 → met
        var report = ApprovalQuorumPlanner.Plan(approvers, 0.5);
        Assert.Equal(7, report.TotalWeight);
        Assert.Equal(4, report.RequiredWeight);
        Assert.True(report.QuorumMet);
    }

    [Fact]
    public void Plan_PartitionsApprovedAndWaiting()
    {
        var approvers = new[]
        {
            new Approver("zed", 1, false),
            new Approver("alice", 1, true),
        };
        var report = ApprovalQuorumPlanner.Plan(approvers, 0.5);
        Assert.Equal(new[] { "alice" }, report.ApprovedBy.ToArray());
        Assert.Equal(new[] { "zed" }, report.WaitingOn.ToArray());
    }

    [Fact]
    public void Plan_AllApproved_AlwaysMet()
    {
        var approvers = new[]
        {
            new Approver("a", 1, true),
            new Approver("b", 1, true),
        };
        var report = ApprovalQuorumPlanner.Plan(approvers, 1.0);
        Assert.True(report.QuorumMet);
        Assert.Empty(report.WaitingOn);
    }

    [Fact]
    public void Plan_ZeroTotalWeight_NotMet()
    {
        var approvers = new[]
        {
            new Approver("a", 0, true),
            new Approver("b", 0, true),
        };
        var report = ApprovalQuorumPlanner.Plan(approvers, 0.5);
        Assert.False(report.QuorumMet);
    }
}
