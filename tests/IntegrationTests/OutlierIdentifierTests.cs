using System;
using System.Linq;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class OutlierIdentifierTests
{
    [Fact]
    public void Identify_Null_Throws() =>
        Assert.Throws<ArgumentNullException>(() => OutlierIdentifier.Identify(null!));

    [Fact]
    public void Identify_BadZThreshold_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => OutlierIdentifier.Identify(Array.Empty<OutlierProbe>(), 0));

    [Fact]
    public void Identify_NegativeIqrK_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => OutlierIdentifier.Identify(Array.Empty<OutlierProbe>(), 3, -1));

    [Fact]
    public void Probe_BlankName_Throws() =>
        Assert.Throws<ArgumentException>(() => new OutlierProbe("", 1));

    [Fact]
    public void Identify_Empty_ZeroOutliers()
    {
        var report = OutlierIdentifier.Identify(Array.Empty<OutlierProbe>());
        Assert.Equal(0, report.OutlierCount);
        Assert.Contains("VL.cog.outlier", report.Reason);
    }

    [Fact]
    public void Identify_AllSimilar_NoOutliers()
    {
        var probes = Enumerable.Range(0, 10).Select(i => new OutlierProbe($"p{i}", 100)).ToArray();
        var report = OutlierIdentifier.Identify(probes);
        Assert.Equal(0, report.OutlierCount);
    }

    [Fact]
    public void Identify_ObviousOutlier_Flagged()
    {
        var probes = new[]
        {
            new OutlierProbe("a", 1),
            new OutlierProbe("b", 2),
            new OutlierProbe("c", 1),
            new OutlierProbe("d", 2),
            new OutlierProbe("e", 1),
            new OutlierProbe("f", 2),
            new OutlierProbe("g", 1000), // extreme outlier
        };
        var report = OutlierIdentifier.Identify(probes, zThreshold: 1.5, iqrK: 1.5);
        Assert.Contains(report.Outliers, o => o.Name == "g");
        Assert.True(report.Outliers[0].Severity > 0);
    }

    [Fact]
    public void Identify_QuartilesComputed()
    {
        var probes = Enumerable.Range(1, 7).Select(i => new OutlierProbe($"p{i}", i)).ToArray();
        var report = OutlierIdentifier.Identify(probes);
        Assert.Equal(4, report.Median, 5);
    }

    [Fact]
    public void Identify_OutliersOrderedBySeverityDesc()
    {
        var probes = new[]
        {
            new OutlierProbe("a", 0),
            new OutlierProbe("b", 0),
            new OutlierProbe("c", 0),
            new OutlierProbe("d", 100),
            new OutlierProbe("e", 200),
        };
        var report = OutlierIdentifier.Identify(probes, zThreshold: 1.0, iqrK: 1.5);
        Assert.True(report.Outliers.Count >= 1);
        for (int i = 1; i < report.Outliers.Count; i++)
            Assert.True(report.Outliers[i - 1].Severity >= report.Outliers[i].Severity);
    }

    [Fact]
    public void Identify_RowsCountMatchesProbes()
    {
        var probes = Enumerable.Range(0, 5).Select(i => new OutlierProbe($"p{i}", i)).ToArray();
        var report = OutlierIdentifier.Identify(probes);
        Assert.Equal(5, report.Rows.Count);
    }
}
