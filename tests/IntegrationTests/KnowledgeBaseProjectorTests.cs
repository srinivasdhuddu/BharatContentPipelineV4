using System;
using System.Linq;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class KnowledgeBaseProjectorTests
{
    [Fact]
    public void Project_NullEntries_Throws()
    {
        Assert.Throws<ArgumentNullException>(() =>
            KnowledgeBaseProjector.Project(null!, new CoveragePolicy(CurrentDayIndex: 100)));
    }

    [Fact]
    public void Project_NullPolicy_Throws()
    {
        Assert.Throws<ArgumentNullException>(() =>
            KnowledgeBaseProjector.Project(Array.Empty<KnowledgeEntry>(), null!));
    }

    [Fact]
    public void Entry_NegativeDay_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new KnowledgeEntry("T", LastUpdatedDayIndex: -1, ReferenceCount: 0));
    }

    [Fact]
    public void Policy_InvalidHorizon_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new CoveragePolicy(CurrentDayIndex: 10, StalenessHorizonDays: 0));
    }

    [Fact]
    public void Project_Empty_Coverage_1()
    {
        var report = KnowledgeBaseProjector.Project(
            Array.Empty<KnowledgeEntry>(),
            new CoveragePolicy(CurrentDayIndex: 100, StalenessHorizonDays: 30));
        Assert.Empty(report.Rows);
        Assert.Equal(1.0, report.Coverage);
        Assert.Contains("VL.cog.knowledge", report.Reason);
    }

    [Fact]
    public void Project_ClassifiesFreshAgingStale()
    {
        var entries = new[]
        {
            new KnowledgeEntry("Fresh", LastUpdatedDayIndex: 95, ReferenceCount: 1),  // age=5 < 15 -> Fresh
            new KnowledgeEntry("Aging", LastUpdatedDayIndex: 80, ReferenceCount: 1),  // age=20 -> Aging
            new KnowledgeEntry("Stale", LastUpdatedDayIndex: 50, ReferenceCount: 1),  // age=50 >= 30 -> Stale
        };
        var report = KnowledgeBaseProjector.Project(
            entries,
            new CoveragePolicy(CurrentDayIndex: 100, StalenessHorizonDays: 30));
        Assert.Equal(1, report.FreshCount);
        Assert.Equal(1, report.AgingCount);
        Assert.Equal(1, report.StaleCount);
    }

    [Fact]
    public void Project_CoverageMath()
    {
        var entries = new[]
        {
            new KnowledgeEntry("A", 0, 0),    // age=100 -> Stale
            new KnowledgeEntry("B", 100, 0),  // age=0 -> Fresh
        };
        var report = KnowledgeBaseProjector.Project(
            entries,
            new CoveragePolicy(CurrentDayIndex: 100, StalenessHorizonDays: 30));
        Assert.Equal(0.5, report.Coverage);
    }

    [Fact]
    public void Project_OrdersByStatusThenAge()
    {
        var entries = new[]
        {
            new KnowledgeEntry("Old", LastUpdatedDayIndex: 0, ReferenceCount: 1),
            new KnowledgeEntry("New", LastUpdatedDayIndex: 99, ReferenceCount: 1),
        };
        var report = KnowledgeBaseProjector.Project(
            entries,
            new CoveragePolicy(CurrentDayIndex: 100, StalenessHorizonDays: 30));
        Assert.Equal("New", report.Rows[0].Topic);
        Assert.Equal("Old", report.Rows[1].Topic);
    }

    [Fact]
    public void Project_FutureUpdate_AgeClampedZero()
    {
        var entries = new[]
        {
            new KnowledgeEntry("Future", LastUpdatedDayIndex: 200, ReferenceCount: 1),
        };
        var report = KnowledgeBaseProjector.Project(
            entries,
            new CoveragePolicy(CurrentDayIndex: 100, StalenessHorizonDays: 30));
        Assert.Equal(0, report.Rows[0].AgeDays);
        Assert.Equal(KnowledgeStatus.Fresh, report.Rows[0].Status);
    }
}
