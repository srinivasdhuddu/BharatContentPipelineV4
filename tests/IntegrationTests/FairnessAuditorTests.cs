using System;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class FairnessAuditorTests
{
    [Fact]
    public void Audit_Null_Throws() =>
        Assert.Throws<ArgumentNullException>(() => FairnessAuditor.Audit(null!));

    [Fact]
    public void Outcome_Negative_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new FairnessOutcome("a", -1));

    [Fact]
    public void Audit_Empty_NoEntities()
    {
        var report = FairnessAuditor.Audit(Array.Empty<FairnessOutcome>());
        Assert.Equal(0, report.EntityCount);
        Assert.Null(report.TopEntity);
        Assert.Contains("VL.cog.fairness", report.Reason);
    }

    [Fact]
    public void Audit_PerfectEquality_GiniZero()
    {
        var report = FairnessAuditor.Audit(new[]
        {
            new FairnessOutcome("a", 5),
            new FairnessOutcome("b", 5),
            new FairnessOutcome("c", 5),
        });
        Assert.Equal(0, report.Gini, 5);
        Assert.Equal(0, report.Range, 5);
        Assert.Equal(1, report.MaxMinRatio, 5);
    }

    [Fact]
    public void Audit_MaxInequality_GiniHigh()
    {
        // [0,0,0,10] → strong inequality
        var report = FairnessAuditor.Audit(new[]
        {
            new FairnessOutcome("a", 0),
            new FairnessOutcome("b", 0),
            new FairnessOutcome("c", 0),
            new FairnessOutcome("d", 10),
        });
        Assert.True(report.Gini > 0.5);
    }

    [Fact]
    public void Audit_TopAndBottom()
    {
        var report = FairnessAuditor.Audit(new[]
        {
            new FairnessOutcome("a", 1),
            new FairnessOutcome("b", 5),
            new FairnessOutcome("c", 10),
        });
        Assert.Equal("a", report.BottomEntity);
        Assert.Equal("c", report.TopEntity);
    }

    [Fact]
    public void Audit_RangeCorrect()
    {
        var report = FairnessAuditor.Audit(new[]
        {
            new FairnessOutcome("a", 2),
            new FairnessOutcome("b", 8),
        });
        Assert.Equal(6, report.Range, 5);
    }

    [Fact]
    public void Audit_MaxMinRatio_NaNWhenMinZero()
    {
        var report = FairnessAuditor.Audit(new[]
        {
            new FairnessOutcome("a", 0),
            new FairnessOutcome("b", 5),
        });
        Assert.True(double.IsNaN(report.MaxMinRatio));
    }

    [Fact]
    public void Audit_AllZero_GiniZero()
    {
        var report = FairnessAuditor.Audit(new[]
        {
            new FairnessOutcome("a", 0),
            new FairnessOutcome("b", 0),
        });
        Assert.Equal(0, report.Gini, 5);
    }

    [Fact]
    public void Audit_MeanComputed()
    {
        var report = FairnessAuditor.Audit(new[]
        {
            new FairnessOutcome("a", 2),
            new FairnessOutcome("b", 4),
            new FairnessOutcome("c", 6),
        });
        Assert.Equal(4, report.Mean, 5);
    }
}
