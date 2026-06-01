using System;
using System.Linq;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class QuantileEstimatorTests
{
    [Fact]
    public void Estimate_MedianOfSequence()
    {
        var r = QuantileEstimator.Estimate(new double[] { 1, 2, 3, 4, 5 }, new[] { 0.5 });
        Assert.Equal(3, r.Rows[0].Value, 6);
        Assert.Equal(3, r.Median, 6);
    }

    [Fact]
    public void Estimate_LinearInterpBetween()
    {
        var r = QuantileEstimator.Estimate(new double[] { 1, 2, 3, 4 }, new[] { 0.25 });
        // pos = 0.25 * 3 = 0.75 -> between sorted[0]=1 and sorted[1]=2 -> 1.75
        Assert.Equal(1.75, r.Rows[0].Value, 6);
    }

    [Fact]
    public void Estimate_MinAndMax()
    {
        var r = QuantileEstimator.Estimate(new double[] { 5, 1, 3 }, new[] { 0.0, 1.0 });
        Assert.Equal(1, r.Min, 6);
        Assert.Equal(5, r.Max, 6);
        Assert.Equal(1, r.Rows[0].Value, 6);
        Assert.Equal(5, r.Rows[1].Value, 6);
    }

    [Fact]
    public void Estimate_RowsPreserveProbabilityOrder()
    {
        var r = QuantileEstimator.Estimate(new double[] { 1, 2, 3 }, new[] { 0.9, 0.1 });
        Assert.Equal(0.9, r.Rows[0].P, 6);
        Assert.Equal(0.1, r.Rows[1].P, 6);
    }

    [Fact]
    public void Estimate_SingleValue()
    {
        var r = QuantileEstimator.Estimate(new[] { 7.0 }, new[] { 0.0, 0.5, 1.0 });
        Assert.All(r.Rows, row => Assert.Equal(7.0, row.Value, 6));
    }

    [Fact]
    public void Estimate_ReasonContainsNamespace()
    {
        var r = QuantileEstimator.Estimate(new double[] { 1, 2 }, new[] { 0.5 });
        Assert.Contains("VL.cog.quantile", r.Reason);
    }

    [Fact]
    public void Estimate_RejectsEmptyValues()
    {
        Assert.Throws<ArgumentException>(() =>
            QuantileEstimator.Estimate(Array.Empty<double>(), new[] { 0.5 }));
    }

    [Fact]
    public void Estimate_RejectsEmptyProbs()
    {
        Assert.Throws<ArgumentException>(() =>
            QuantileEstimator.Estimate(new double[] { 1, 2 }, Array.Empty<double>()));
    }

    [Fact]
    public void Estimate_RejectsProbabilityOutOfRange()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            QuantileEstimator.Estimate(new double[] { 1, 2 }, new[] { 1.5 }));
    }

    [Fact]
    public void Estimate_RejectsNonFiniteValue()
    {
        Assert.Throws<ArgumentException>(() =>
            QuantileEstimator.Estimate(new[] { 1.0, double.PositiveInfinity }, new[] { 0.5 }));
    }
}
