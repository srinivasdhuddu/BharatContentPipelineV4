using System;
using System.Linq;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class QualityScoreProjectorTests
{
    [Fact]
    public void Project_Null_Throws() =>
        Assert.Throws<ArgumentNullException>(() => QualityScoreProjector.Project(null!));

    [Fact]
    public void Dimension_BadScore_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new QualityDimension("x", 1.5, 1));

    [Fact]
    public void Dimension_NegativeWeight_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new QualityDimension("x", 0.5, -1));

    [Fact]
    public void Project_Empty_FailBand()
    {
        var report = QualityScoreProjector.Project(Array.Empty<QualityDimension>());
        Assert.Equal("fail", report.Band);
        Assert.Equal(0, report.CompositeScore);
        Assert.Contains("VL.cog.quality", report.Reason);
    }

    [Fact]
    public void Project_AllPerfect_GoldBand()
    {
        var dims = new[]
        {
            new QualityDimension("a", 1.0, 1),
            new QualityDimension("b", 1.0, 1),
        };
        var report = QualityScoreProjector.Project(dims);
        Assert.Equal("gold", report.Band);
        Assert.Equal(1.0, report.CompositeScore, 5);
    }

    [Fact]
    public void Project_WeightedComposite()
    {
        // 0.5 weight 1, 1.0 weight 3 → (0.5+3.0)/4 = 0.875
        var dims = new[]
        {
            new QualityDimension("a", 0.5, 1),
            new QualityDimension("b", 1.0, 3),
        };
        var report = QualityScoreProjector.Project(dims);
        Assert.Equal(0.875, report.CompositeScore, 5);
    }

    [Fact]
    public void Project_BandsAtThresholds()
    {
        var silver = QualityScoreProjector.Project(new[] { new QualityDimension("x", 0.7, 1) });
        Assert.Equal("silver", silver.Band);

        var bronze = QualityScoreProjector.Project(new[] { new QualityDimension("x", 0.5, 1) });
        Assert.Equal("bronze", bronze.Band);

        var fail = QualityScoreProjector.Project(new[] { new QualityDimension("x", 0.49, 1) });
        Assert.Equal("fail", fail.Band);
    }

    [Fact]
    public void Project_ZeroWeights_ZeroComposite()
    {
        var dims = new[] { new QualityDimension("x", 1.0, 0) };
        var report = QualityScoreProjector.Project(dims);
        Assert.Equal(0, report.CompositeScore, 5);
        Assert.Equal("fail", report.Band);
    }

    [Fact]
    public void Project_RowsOrderedByContributionDesc()
    {
        var dims = new[]
        {
            new QualityDimension("low", 0.1, 1),
            new QualityDimension("high", 1.0, 5),
        };
        var report = QualityScoreProjector.Project(dims);
        Assert.Equal("high", report.Rows[0].Name);
    }

    [Fact]
    public void Project_TotalWeightReported()
    {
        var dims = new[]
        {
            new QualityDimension("a", 1, 2),
            new QualityDimension("b", 1, 3),
        };
        var report = QualityScoreProjector.Project(dims);
        Assert.Equal(5, report.TotalWeight, 5);
    }

    [Fact]
    public void Project_BandGoldExactlyAt085()
    {
        var report = QualityScoreProjector.Project(new[] { new QualityDimension("x", 0.85, 1) });
        Assert.Equal("gold", report.Band);
    }
}
