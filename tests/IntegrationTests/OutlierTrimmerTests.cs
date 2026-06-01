using System;
using System.Linq;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class OutlierTrimmerTests
{
    private static AnomalySample[] WithOutliers() => new[]
    {
        new AnomalySample("a", 1),
        new AnomalySample("b", 2),
        new AnomalySample("c", 3),
        new AnomalySample("d", 4),
        new AnomalySample("e", 5),
        new AnomalySample("f", 6),
        new AnomalySample("g", 7),
        new AnomalySample("h", 8),
        new AnomalySample("i", 100),
    };

    [Fact]
    public void Trim_FlagsOutOfFence()
    {
        var r = OutlierTrimmer.Trim(WithOutliers(), k: 1.5);
        Assert.False(r.Rows.Single(x => x.Id == "i").Kept);
        Assert.True(r.Rows.Single(x => x.Id == "e").Kept);
    }

    [Fact]
    public void Trim_CountsKeptAndTrimmed()
    {
        var r = OutlierTrimmer.Trim(WithOutliers(), k: 1.5);
        Assert.Equal(8, r.KeptCount);
        Assert.Equal(1, r.TrimmedCount);
    }

    [Fact]
    public void Trim_RetainedFractionIsKeptOverN()
    {
        var r = OutlierTrimmer.Trim(WithOutliers(), k: 1.5);
        Assert.Equal(8.0 / 9.0, r.RetainedFraction, 6);
    }

    [Fact]
    public void Trim_FenceMatchesQ1Q3()
    {
        var r = OutlierTrimmer.Trim(WithOutliers(), k: 1.5);
        Assert.Equal(r.Q1 - 1.5 * r.Iqr, r.LowerFence, 6);
        Assert.Equal(r.Q3 + 1.5 * r.Iqr, r.UpperFence, 6);
    }

    [Fact]
    public void Trim_NoOutliersWithinFence()
    {
        var arr = Enumerable.Range(1, 10)
            .Select(i => new AnomalySample($"s{i}", i)).ToArray();
        var r = OutlierTrimmer.Trim(arr, k: 1.5);
        Assert.Equal(10, r.KeptCount);
        Assert.Equal(0, r.TrimmedCount);
    }

    [Fact]
    public void Trim_LargerKKeepsMore()
    {
        var rTight = OutlierTrimmer.Trim(WithOutliers(), k: 1.5);
        var rWide = OutlierTrimmer.Trim(WithOutliers(), k: 50.0);
        Assert.True(rWide.KeptCount >= rTight.KeptCount);
    }

    [Fact]
    public void Trim_ReasonContainsNamespace()
    {
        var r = OutlierTrimmer.Trim(WithOutliers(), k: 1.5);
        Assert.Contains("VL.cog.outliertrim", r.Reason);
    }

    [Fact]
    public void Trim_RejectsFewerThanFour()
    {
        Assert.Throws<ArgumentException>(() =>
            OutlierTrimmer.Trim(new[]
            {
                new AnomalySample("a", 1), new AnomalySample("b", 2), new AnomalySample("c", 3)
            }));
    }

    [Fact]
    public void Trim_RejectsNonPositiveK()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            OutlierTrimmer.Trim(WithOutliers(), k: 0));
    }

    [Fact]
    public void Trim_RowsPreserveInputOrder()
    {
        var r = OutlierTrimmer.Trim(WithOutliers(), k: 1.5);
        Assert.Equal(new[] { "a", "b", "c", "d", "e", "f", "g", "h", "i" }, r.Rows.Select(x => x.Id));
    }
}
