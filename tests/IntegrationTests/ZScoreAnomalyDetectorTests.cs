using System;
using System.Linq;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class ZScoreAnomalyDetectorTests
{
    private static AnomalySample[] Mostly() => new[]
    {
        new AnomalySample("a", 10),
        new AnomalySample("b", 11),
        new AnomalySample("c", 9),
        new AnomalySample("d", 10),
        new AnomalySample("e", 100),
    };

    [Fact]
    public void Detect_FlagsLargeZ()
    {
        var r = ZScoreAnomalyDetector.Detect(Mostly(), threshold: 1.5);
        Assert.True(r.Rows.Single(x => x.Id == "e").Anomaly);
        Assert.False(r.Rows.Single(x => x.Id == "a").Anomaly);
    }

    [Fact]
    public void Detect_TopAnomalyIsMaxAbsZ()
    {
        var r = ZScoreAnomalyDetector.Detect(Mostly(), threshold: 1.5);
        Assert.Equal("e", r.TopAnomalyId);
    }

    [Fact]
    public void Detect_MeanIsArithmeticMean()
    {
        var r = ZScoreAnomalyDetector.Detect(Mostly(), threshold: 1.5);
        Assert.Equal((10 + 11 + 9 + 10 + 100) / 5.0, r.Mean, 6);
    }

    [Fact]
    public void Detect_CountsAnomalies()
    {
        var r = ZScoreAnomalyDetector.Detect(Mostly(), threshold: 1.5);
        Assert.Equal(1, r.AnomalyCount);
    }

    [Fact]
    public void Detect_ZeroVarianceYieldsZeroZ()
    {
        var samples = new[]
        {
            new AnomalySample("a", 5),
            new AnomalySample("b", 5),
            new AnomalySample("c", 5),
        };
        var r = ZScoreAnomalyDetector.Detect(samples, threshold: 2.0);
        Assert.All(r.Rows, row => Assert.Equal(0, row.ZScore, 6));
        Assert.Equal(0, r.AnomalyCount);
    }

    [Fact]
    public void Detect_ReasonContainsNamespace()
    {
        var r = ZScoreAnomalyDetector.Detect(Mostly(), threshold: 1.5);
        Assert.Contains("VL.cog.zanomaly", r.Reason);
    }

    [Fact]
    public void Detect_RejectsFewerThanTwo()
    {
        Assert.Throws<ArgumentException>(() =>
            ZScoreAnomalyDetector.Detect(new[] { new AnomalySample("a", 1) }));
    }

    [Fact]
    public void Detect_RejectsNonPositiveThreshold()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            ZScoreAnomalyDetector.Detect(Mostly(), threshold: 0));
    }

    [Fact]
    public void Sample_RejectsNonFiniteValue()
    {
        Assert.Throws<ArgumentException>(() => new AnomalySample("a", double.NaN));
    }

    [Fact]
    public void Detect_StdDevIsPopulationStd()
    {
        var samples = new[]
        {
            new AnomalySample("a", 0),
            new AnomalySample("b", 2),
        };
        var r = ZScoreAnomalyDetector.Detect(samples, threshold: 5);
        Assert.Equal(1.0, r.Mean, 6);
        Assert.Equal(1.0, r.StdDev, 6);
    }
}
