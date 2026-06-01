using System;
using System.Linq;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class ThresholdLearnerTests
{
    [Fact]
    public void Learn_Null_Throws() =>
        Assert.Throws<ArgumentNullException>(() => ThresholdLearner.Learn(null!));

    [Fact]
    public void Probe_BadLabel_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new LabelledProbe(0.5, 2));

    [Fact]
    public void Learn_Empty_ReturnsZero()
    {
        var report = ThresholdLearner.Learn(Array.Empty<LabelledProbe>());
        Assert.Equal(0, report.ProbeCount);
        Assert.Contains("VL.cog.threshold", report.Reason);
    }

    [Fact]
    public void Learn_PerfectSeparation_F1One()
    {
        var probes = new[]
        {
            new LabelledProbe(0.1, 0),
            new LabelledProbe(0.2, 0),
            new LabelledProbe(0.8, 1),
            new LabelledProbe(0.9, 1),
        };
        var report = ThresholdLearner.Learn(probes);
        Assert.Equal(1.0, report.BestF1, 5);
        Assert.True(report.BestThreshold > 0.2 && report.BestThreshold <= 0.8);
    }

    [Fact]
    public void Learn_AllNegative_F1Zero()
    {
        var probes = new[]
        {
            new LabelledProbe(0.1, 0),
            new LabelledProbe(0.2, 0),
        };
        var report = ThresholdLearner.Learn(probes);
        Assert.Equal(0, report.BestF1, 5);
    }

    [Fact]
    public void Learn_PositiveCount()
    {
        var probes = new[]
        {
            new LabelledProbe(0.1, 0),
            new LabelledProbe(0.9, 1),
        };
        var report = ThresholdLearner.Learn(probes);
        Assert.Equal(1, report.PositiveCount);
    }

    [Fact]
    public void Learn_Imperfect_HigherF1Wins()
    {
        var probes = new[]
        {
            new LabelledProbe(0.1, 0),
            new LabelledProbe(0.4, 1),
            new LabelledProbe(0.6, 0),
            new LabelledProbe(0.9, 1),
        };
        var report = ThresholdLearner.Learn(probes);
        Assert.True(report.BestF1 > 0);
    }

    [Fact]
    public void Learn_RowsCoverAllUniqueScoresPlusSentinel()
    {
        var probes = new[]
        {
            new LabelledProbe(0.5, 1),
            new LabelledProbe(0.5, 0),
        };
        var report = ThresholdLearner.Learn(probes);
        Assert.True(report.Rows.Count >= 2);
    }

    [Fact]
    public void Learn_ThresholdAtScoreClassifiesAsPositive()
    {
        var probes = new[]
        {
            new LabelledProbe(0.5, 1),
        };
        var report = ThresholdLearner.Learn(probes);
        Assert.Equal(1.0, report.BestF1, 5);
    }

    [Fact]
    public void Learn_PrecisionRecallCoherent()
    {
        var probes = new[]
        {
            new LabelledProbe(0.1, 0),
            new LabelledProbe(0.9, 1),
        };
        var report = ThresholdLearner.Learn(probes);
        foreach (var r in report.Rows)
        {
            Assert.InRange(r.Precision, 0, 1);
            Assert.InRange(r.Recall, 0, 1);
            Assert.InRange(r.F1, 0, 1);
        }
    }
}
