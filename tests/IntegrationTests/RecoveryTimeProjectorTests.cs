using System;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class RecoveryTimeProjectorTests
{
    [Fact]
    public void Project_Null_Throws() =>
        Assert.Throws<ArgumentNullException>(() => RecoveryTimeProjector.Project(null!));

    [Fact]
    public void Step_NegativeDuration_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new RecoveryTask("s", -1, 0));

    [Fact]
    public void Step_NegativeRpo_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new RecoveryTask("s", 1, -1));

    [Fact]
    public void Project_Empty_Zero()
    {
        var report = RecoveryTimeProjector.Project(Array.Empty<RecoveryTask>());
        Assert.Equal(0, report.Rto);
        Assert.Null(report.CriticalStep);
        Assert.Contains("VL.cog.recovery", report.Reason);
    }

    [Fact]
    public void Project_DuplicateName_Throws()
    {
        Assert.Throws<ArgumentException>(() => RecoveryTimeProjector.Project(new[]
        {
            new RecoveryTask("a", 1, 0),
            new RecoveryTask("a", 1, 0),
        }));
    }

    [Fact]
    public void Project_MissingDep_Throws()
    {
        Assert.Throws<ArgumentException>(() => RecoveryTimeProjector.Project(new[]
        {
            new RecoveryTask("a", 1, 0, DependsOn: "ghost"),
        }));
    }

    [Fact]
    public void Project_Cycle_Throws()
    {
        Assert.Throws<ArgumentException>(() => RecoveryTimeProjector.Project(new[]
        {
            new RecoveryTask("a", 1, 0, DependsOn: "b"),
            new RecoveryTask("b", 1, 0, DependsOn: "a"),
        }));
    }

    [Fact]
    public void Project_LongestPathRto()
    {
        // a (3) → b (5) ; c (10)  → critical=c at 10
        var report = RecoveryTimeProjector.Project(new[]
        {
            new RecoveryTask("a", 3, 0),
            new RecoveryTask("b", 5, 0, DependsOn: "a"),
            new RecoveryTask("c", 10, 0),
        });
        Assert.Equal(10, report.Rto, 5);
        Assert.Equal("c", report.CriticalStep);
    }

    [Fact]
    public void Project_ChainedRto()
    {
        var report = RecoveryTimeProjector.Project(new[]
        {
            new RecoveryTask("a", 3, 0),
            new RecoveryTask("b", 5, 0, DependsOn: "a"),
        });
        Assert.Equal(8, report.Rto, 5);
        Assert.Equal("b", report.CriticalStep);
    }

    [Fact]
    public void Project_RpoIsMax()
    {
        var report = RecoveryTimeProjector.Project(new[]
        {
            new RecoveryTask("a", 1, 5),
            new RecoveryTask("b", 1, 12),
            new RecoveryTask("c", 1, 7),
        });
        Assert.Equal(12, report.Rpo, 5);
    }

    [Fact]
    public void Project_RowsOrderedByName()
    {
        var report = RecoveryTimeProjector.Project(new[]
        {
            new RecoveryTask("zzz", 1, 0),
            new RecoveryTask("aaa", 1, 0),
        });
        Assert.Equal("aaa", report.Rows[0].Name);
    }
}
