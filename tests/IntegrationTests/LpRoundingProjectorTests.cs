using System;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class LpRoundingProjectorTests
{
    [Fact]
    public void Round_HalfThreshold_RoundsDeterministically()
    {
        var x = new[] { 0.2, 0.5, 0.7, 0.0, 1.0 };
        var r = LpRoundingProjector.Round(x);
        Assert.Equal(new[] { 0, 1, 1, 0, 1 }, r.Rounded);
        Assert.Equal(3, r.OneCount);
    }

    [Fact]
    public void Round_VertexCoverFeasibility_Holds()
    {
        // For LP relaxation of vertex cover x_u + x_v >= 1, after tau=0.5 rounding
        // at least one endpoint is in cover.
        var x = new[] { 0.5, 0.5, 0.4, 0.6 };
        var r = LpRoundingProjector.Round(x);
        // Edge (0,1): both 0.5 -> both rounded to 1.
        Assert.Equal(1, r.Rounded[0]);
        Assert.Equal(1, r.Rounded[1]);
        // Edge (2,3): 0.4+0.6=1 -> 3 in cover.
        Assert.Equal(1, r.Rounded[3]);
    }

    [Fact]
    public void Round_CustomThreshold_Works()
    {
        var x = new[] { 0.3, 0.7 };
        var r = LpRoundingProjector.Round(x, 0.7);
        Assert.Equal(new[] { 0, 1 }, r.Rounded);
        Assert.Equal(0.7, r.Threshold);
    }

    [Fact]
    public void Round_ValidatesRange()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => LpRoundingProjector.Round(new[] { -0.1, 0.5 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => LpRoundingProjector.Round(new[] { 0.5, 1.1 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => LpRoundingProjector.Round(new[] { 0.5 }, -0.1));
        Assert.Throws<ArgumentOutOfRangeException>(() => LpRoundingProjector.Round(new[] { 0.5 }, 1.1));
    }

    [Fact]
    public void Round_EmptyInput_Throws()
    {
        Assert.Throws<ArgumentException>(() => LpRoundingProjector.Round(Array.Empty<double>()));
    }

    [Fact]
    public void Round_AllZero_ProducesAllZero()
    {
        var r = LpRoundingProjector.Round(new[] { 0.0, 0.0, 0.0 });
        Assert.Equal(0, r.OneCount);
    }
}
