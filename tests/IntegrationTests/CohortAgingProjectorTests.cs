using System;
using System.Linq;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class CohortAgingProjectorTests
{
    [Fact]
    public void Project_Null_Throws() =>
        Assert.Throws<ArgumentNullException>(() => CohortAgingProjector.Project(null!));

    [Fact]
    public void Entity_NegativeAge_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new CohortEntity("e", -1, true));

    [Fact]
    public void Entity_EmptyId_Throws() =>
        Assert.Throws<ArgumentException>(() => new CohortEntity(" ", 0, true));

    [Fact]
    public void Project_Empty_FiveZeroBands()
    {
        var report = CohortAgingProjector.Project(Array.Empty<CohortEntity>());
        Assert.Equal(5, report.Rows.Count);
        Assert.All(report.Rows, r => Assert.Equal(0, r.Total));
        Assert.Contains("VL.cog.cohortaging", report.Reason);
    }

    [Fact]
    public void Project_BandPlacement()
    {
        var report = CohortAgingProjector.Project(new[]
        {
            new CohortEntity("a", 0, true),
            new CohortEntity("b", 6, true),
            new CohortEntity("c", 7, true),
            new CohortEntity("d", 29, true),
            new CohortEntity("e", 30, true),
            new CohortEntity("f", 89, true),
            new CohortEntity("g", 90, true),
            new CohortEntity("h", 364, true),
            new CohortEntity("i", 365, true),
            new CohortEntity("j", 1000, true),
        });
        Assert.Equal(2, report.Rows[0].Total);
        Assert.Equal(2, report.Rows[1].Total);
        Assert.Equal(2, report.Rows[2].Total);
        Assert.Equal(2, report.Rows[3].Total);
        Assert.Equal(2, report.Rows[4].Total);
    }

    [Fact]
    public void Project_ActiveDormantSplit()
    {
        var report = CohortAgingProjector.Project(new[]
        {
            new CohortEntity("a", 5, true),
            new CohortEntity("b", 5, false),
            new CohortEntity("c", 5, false),
        });
        var band = report.Rows[0];
        Assert.Equal(3, band.Total);
        Assert.Equal(1, band.Active);
        Assert.Equal(2, band.Dormant);
        Assert.Equal(1.0 / 3.0, band.ActiveRatio, 5);
    }

    [Fact]
    public void Project_OverallRatio()
    {
        var report = CohortAgingProjector.Project(new[]
        {
            new CohortEntity("a", 1, true),
            new CohortEntity("b", 1, false),
        });
        Assert.Equal(0.5, report.OverallActiveRatio, 5);
    }

    [Fact]
    public void Project_TotalCounts()
    {
        var report = CohortAgingProjector.Project(new[]
        {
            new CohortEntity("a", 1, true),
            new CohortEntity("b", 1, true),
            new CohortEntity("c", 1, false),
        });
        Assert.Equal(3, report.EntityCount);
        Assert.Equal(2, report.ActiveCount);
        Assert.Equal(1, report.DormantCount);
    }

    [Fact]
    public void Project_BandLabelsOrdered()
    {
        var report = CohortAgingProjector.Project(Array.Empty<CohortEntity>());
        Assert.Equal("[0,7)", report.Rows[0].Band);
        Assert.Equal("[365,inf)", report.Rows[4].Band);
    }

    [Fact]
    public void Project_HighAgeBucket()
    {
        var report = CohortAgingProjector.Project(new[]
        {
            new CohortEntity("a", 1_000_000, true),
        });
        Assert.Equal(1, report.Rows[4].Total);
    }
}
