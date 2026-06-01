using System;
using System.Linq;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class SeasonalDecomposerTests
{
    // 4-period strong seasonal: [1,2,3,4,1,2,3,4,...]
    private static double[] Seasonal4(int periods = 4)
        => Enumerable.Range(0, periods).SelectMany(_ => new double[] { 1, 2, 3, 4 }).ToArray();

    [Fact]
    public void Decompose_OverallMeanIsArithmetic()
    {
        var r = SeasonalDecomposer.Decompose(Seasonal4(), period: 4);
        Assert.Equal(2.5, r.OverallMean, 6);
    }

    [Fact]
    public void Decompose_SeasonalProfileSumsToZero()
    {
        var r = SeasonalDecomposer.Decompose(Seasonal4(), period: 4);
        Assert.Equal(0, r.SeasonalProfile.Sum(), 6);
    }

    [Fact]
    public void Decompose_StrongSeasonalHasHighStrength()
    {
        var r = SeasonalDecomposer.Decompose(Seasonal4(periods: 6), period: 4);
        Assert.True(r.SeasonalStrength > 0.9);
        Assert.True(r.ResidualVariance < 1e-10);
    }

    [Fact]
    public void Decompose_FlatSeriesHasZeroStrength()
    {
        var arr = Enumerable.Repeat(7.0, 16).ToArray();
        var r = SeasonalDecomposer.Decompose(arr, period: 4);
        Assert.Equal(0, r.SeasonalStrength, 6);
    }

    [Fact]
    public void Decompose_RowCountEqualsN()
    {
        var arr = Seasonal4(periods: 5);
        var r = SeasonalDecomposer.Decompose(arr, period: 4);
        Assert.Equal(arr.Length, r.Rows.Count);
    }

    [Fact]
    public void Decompose_ProfileLengthEqualsPeriod()
    {
        var r = SeasonalDecomposer.Decompose(Seasonal4(), period: 4);
        Assert.Equal(4, r.SeasonalProfile.Count);
    }

    [Fact]
    public void Decompose_ReasonContainsNamespace()
    {
        var r = SeasonalDecomposer.Decompose(Seasonal4(), period: 4);
        Assert.Contains("VL.cog.seasonal", r.Reason);
    }

    [Fact]
    public void Decompose_RejectsPeriodBelowTwo()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SeasonalDecomposer.Decompose(Seasonal4(), period: 1));
    }

    [Fact]
    public void Decompose_RejectsTooFewSamples()
    {
        Assert.Throws<ArgumentException>(() =>
            SeasonalDecomposer.Decompose(new double[] { 1, 2, 3, 4, 5 }, period: 4));
    }

    [Fact]
    public void Decompose_RejectsNonFinite()
    {
        Assert.Throws<ArgumentException>(() =>
            SeasonalDecomposer.Decompose(new double[] { 1, 2, double.NaN, 4, 5, 6, 7, 8 }, period: 4));
    }
}
