using System;
using System.Collections.Generic;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class ShapleyValueProjectorTests
{
    [Fact]
    public void Project_TwoPlayerSymmetric_SplitsEvenly()
    {
        // v({}) = 0, v({0}) = 0, v({1}) = 0, v({0,1}) = 10.
        var v = new Dictionary<long, double>
        {
            [1L] = 0, [2L] = 0, [3L] = 10,
        };
        var r = ShapleyValueProjector.Project(2, v);
        Assert.Equal(5.0, r.Values[0], 9);
        Assert.Equal(5.0, r.Values[1], 9);
        Assert.Equal(10.0, r.Sum, 9);
    }

    [Fact]
    public void Project_SoloContributorOnly_AllValueToHim()
    {
        // v({0}) = 5, v({1}) = 0, v({0,1}) = 5. Player 0 contributes everything.
        var v = new Dictionary<long, double>
        {
            [1L] = 5, [2L] = 0, [3L] = 5,
        };
        var r = ShapleyValueProjector.Project(2, v);
        Assert.Equal(5.0, r.Values[0], 9);
        Assert.Equal(0.0, r.Values[1], 9);
    }

    [Fact]
    public void Project_ThreePlayerSymmetric_SplitsEvenly()
    {
        var grand = 7L; // 0b111
        var v = new Dictionary<long, double>
        {
            [1L] = 0, [2L] = 0, [4L] = 0,
            [3L] = 0, [5L] = 0, [6L] = 0,
            [grand] = 9,
        };
        var r = ShapleyValueProjector.Project(3, v);
        Assert.Equal(3.0, r.Values[0], 9);
        Assert.Equal(3.0, r.Values[1], 9);
        Assert.Equal(3.0, r.Values[2], 9);
    }

    [Fact]
    public void Project_EfficiencyAxiom_SumEqualsGrandValue()
    {
        // Arbitrary game; sum of Shapley values should equal v(N).
        var v = new Dictionary<long, double>
        {
            [1L] = 1, [2L] = 2, [4L] = 3,
            [3L] = 4, [5L] = 5, [6L] = 6,
            [7L] = 12,
        };
        var r = ShapleyValueProjector.Project(3, v);
        Assert.Equal(12.0, r.Sum, 9);
    }

    [Fact]
    public void Project_NullPlayer_GetsZero()
    {
        // Player 2 is a null player: adding them changes nothing.
        var v = new Dictionary<long, double>
        {
            [1L] = 1, [2L] = 2, [4L] = 0,
            [3L] = 5, [5L] = 1, [6L] = 2,
            [7L] = 5,
        };
        var r = ShapleyValueProjector.Project(3, v);
        Assert.Equal(0.0, r.Values[2], 9);
    }

    [Fact]
    public void Project_OnePlayer_ValueEqualsSelf()
    {
        var v = new Dictionary<long, double> { [1L] = 7 };
        var r = ShapleyValueProjector.Project(1, v);
        Assert.Equal(7.0, r.Values[0], 9);
    }

    [Fact]
    public void Project_MissingCoalition_TreatedAsZero()
    {
        // Only grand coalition specified.
        var v = new Dictionary<long, double> { [3L] = 8 };
        var r = ShapleyValueProjector.Project(2, v);
        Assert.Equal(4.0, r.Values[0], 9);
        Assert.Equal(4.0, r.Values[1], 9);
    }

    [Fact]
    public void Project_NullDictionary_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => ShapleyValueProjector.Project(2, null!));
    }

    [Fact]
    public void Project_ZeroPlayers_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            ShapleyValueProjector.Project(0, new Dictionary<long, double>()));
    }

    [Fact]
    public void Project_TooManyPlayers_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            ShapleyValueProjector.Project(21, new Dictionary<long, double>()));
    }
}
