using System;
using System.Linq;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class PolicyComplianceAuditorTests
{
    [Fact]
    public void Audit_Null_Throws() =>
        Assert.Throws<ArgumentNullException>(() => PolicyComplianceAuditor.Audit(null!));

    [Fact]
    public void Assertion_MaxLessThanMin_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new PolicyAssertion("m", 0.5, 1.0, 0.5));

    [Fact]
    public void Audit_Empty_Ratio_1()
    {
        var report = PolicyComplianceAuditor.Audit(Array.Empty<PolicyAssertion>());
        Assert.Equal(1.0, report.ComplianceRatio);
        Assert.Contains("VL.cog.policy", report.Reason);
    }

    [Fact]
    public void Audit_AllCompliant()
    {
        var asserts = new[]
        {
            new PolicyAssertion("a", 0.5, 0.0, 1.0),
            new PolicyAssertion("b", 0.7, 0.5, 1.0),
        };
        var report = PolicyComplianceAuditor.Audit(asserts);
        Assert.Equal(2, report.CompliantCount);
        Assert.Equal(0, report.ViolationCount);
        Assert.Equal(1.0, report.ComplianceRatio);
    }

    [Fact]
    public void Audit_DetectsViolation_BelowMin()
    {
        var asserts = new[] { new PolicyAssertion("a", -0.1, 0.0, 1.0) };
        var report = PolicyComplianceAuditor.Audit(asserts);
        Assert.Equal(1, report.ViolationCount);
        Assert.Equal(0.1, report.Rows[0].Deviation, 5);
    }

    [Fact]
    public void Audit_DetectsViolation_AboveMax()
    {
        var asserts = new[] { new PolicyAssertion("a", 1.5, 0.0, 1.0) };
        var report = PolicyComplianceAuditor.Audit(asserts);
        Assert.False(report.Rows[0].Compliant);
        Assert.Equal(0.5, report.Rows[0].Deviation, 5);
    }

    [Fact]
    public void Audit_OrdersViolationsFirst()
    {
        var asserts = new[]
        {
            new PolicyAssertion("ok", 0.5, 0.0, 1.0),
            new PolicyAssertion("bad", 1.5, 0.0, 1.0),
        };
        var report = PolicyComplianceAuditor.Audit(asserts);
        Assert.Equal("bad", report.Rows[0].MetricName);
    }

    [Fact]
    public void Audit_RatioMath()
    {
        var asserts = new[]
        {
            new PolicyAssertion("a", 0.5, 0.0, 1.0),
            new PolicyAssertion("b", 1.5, 0.0, 1.0),
            new PolicyAssertion("c", 2.5, 0.0, 1.0),
            new PolicyAssertion("d", 0.0, 0.0, 1.0),
        };
        var report = PolicyComplianceAuditor.Audit(asserts);
        Assert.Equal(0.5, report.ComplianceRatio);
    }

    [Fact]
    public void Audit_BoundaryInclusive()
    {
        var asserts = new[] { new PolicyAssertion("a", 1.0, 0.0, 1.0) };
        var report = PolicyComplianceAuditor.Audit(asserts);
        Assert.True(report.Rows[0].Compliant);
    }
}
