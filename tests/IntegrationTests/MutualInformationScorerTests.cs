using System;
using System.Linq;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class MutualInformationScorerTests
{
    [Fact]
    public void Score_PerfectDependence_MIEqualsHx()
    {
        // Y = X: I(X;Y) = H(X) = H(Y) = log2(2) = 1
        var s = new[]
        {
            new JointSample("a", "1"),
            new JointSample("b", "2"),
            new JointSample("a", "1"),
            new JointSample("b", "2"),
        };

        var r = MutualInformationScorer.Score(s);

        Assert.Equal(1.0, r.MutualInformation, 6);
        Assert.Equal(1.0, r.Hx, 6);
        Assert.Equal(1.0, r.Hy, 6);
        Assert.Equal(1.0, r.NormalizedSymmetric, 6);
        Assert.Contains("VL.cog.mi", r.Reason);
    }

    [Fact]
    public void Score_Independence_NearZeroMI()
    {
        // Balanced 2x2 cells -> X and Y independent -> I(X;Y) = 0
        var s = new[]
        {
            new JointSample("a", "1"),
            new JointSample("a", "2"),
            new JointSample("b", "1"),
            new JointSample("b", "2"),
        };

        var r = MutualInformationScorer.Score(s);

        Assert.Equal(0.0, r.MutualInformation, 6);
        Assert.Equal(0.0, r.NormalizedSymmetric, 6);
    }

    [Fact]
    public void Score_ConstantX_ZeroMI()
    {
        var s = new[]
        {
            new JointSample("a", "1"),
            new JointSample("a", "2"),
            new JointSample("a", "1"),
        };

        var r = MutualInformationScorer.Score(s);

        Assert.Equal(0.0, r.Hx, 6);
        Assert.Equal(0.0, r.MutualInformation, 6);
    }

    [Fact]
    public void Score_NMIInUnitInterval()
    {
        var s = new[]
        {
            new JointSample("a", "1"),
            new JointSample("b", "2"),
            new JointSample("a", "2"),
            new JointSample("b", "1"),
            new JointSample("a", "1"),
        };

        var r = MutualInformationScorer.Score(s);

        Assert.InRange(r.NormalizedSymmetric, 0.0, 1.0 + 1e-9);
    }

    [Fact]
    public void Score_HxyEqualsHxPlusHyMinusMi()
    {
        var s = new[]
        {
            new JointSample("a", "1"),
            new JointSample("a", "2"),
            new JointSample("b", "1"),
            new JointSample("b", "2"),
            new JointSample("a", "1"),
        };

        var r = MutualInformationScorer.Score(s);

        Assert.Equal(r.Hx + r.Hy - r.MutualInformation, r.Hxy, 6);
    }

    [Fact]
    public void Score_CardinalityCounted()
    {
        var s = new[]
        {
            new JointSample("a", "1"),
            new JointSample("b", "2"),
            new JointSample("c", "3"),
        };

        var r = MutualInformationScorer.Score(s);

        Assert.Equal(3, r.CardinalityX);
        Assert.Equal(3, r.CardinalityY);
    }

    [Fact]
    public void Score_EmptySamples_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            MutualInformationScorer.Score(Array.Empty<JointSample>()));
    }

    [Fact]
    public void Score_NullSamples_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => MutualInformationScorer.Score(null!));
    }

    [Fact]
    public void Score_BlankFields_Throw()
    {
        Assert.Throws<ArgumentException>(() => new JointSample(" ", "1"));
        Assert.Throws<ArgumentException>(() => new JointSample("a", " "));
    }

    [Fact]
    public void Score_MiNonNegative()
    {
        var s = new[]
        {
            new JointSample("a", "1"),
            new JointSample("a", "1"),
            new JointSample("b", "2"),
        };

        var r = MutualInformationScorer.Score(s);

        Assert.True(r.MutualInformation >= 0);
    }
}
