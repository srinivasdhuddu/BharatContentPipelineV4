using System;
using System.Collections.Generic;
using System.Linq;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class MinimumEnclosingCircleWelzlTests
{
    [Fact]
    public void TwoPoints_CircleHasDiameterEqualToDistance()
    {
        var pts = new List<Point2D> { new(0, 0), new(6, 8) };
        var c = MinimumEnclosingCircleWelzl.Compute(pts);
        Assert.Equal(3, c.Cx, 12);
        Assert.Equal(4, c.Cy, 12);
        Assert.Equal(5, c.Radius, 12);
    }

    [Fact]
    public void UnitSquare_CircleIsCircumscribed()
    {
        var pts = new List<Point2D> { new(0, 0), new(1, 0), new(1, 1), new(0, 1) };
        var c = MinimumEnclosingCircleWelzl.Compute(pts);
        Assert.Equal(0.5, c.Cx, 9);
        Assert.Equal(0.5, c.Cy, 9);
        Assert.Equal(Math.Sqrt(2) / 2, c.Radius, 9);
    }

    [Fact]
    public void Random_AllPointsInside()
    {
        var rng = new Random(11);
        var pts = Enumerable.Range(0, 200)
            .Select(_ => new Point2D(rng.NextDouble() * 50, rng.NextDouble() * 50))
            .ToList();
        var c = MinimumEnclosingCircleWelzl.Compute(pts);
        foreach (var p in pts)
        {
            double dx = p.X - c.Cx, dy = p.Y - c.Cy;
            double d = Math.Sqrt(dx * dx + dy * dy);
            Assert.True(d <= c.Radius + 1e-6, $"point ({p.X},{p.Y}) outside MEC by {d - c.Radius}");
        }
    }

    [Fact]
    public void Compute_Validates_Inputs()
    {
        Assert.Throws<ArgumentNullException>(() => MinimumEnclosingCircleWelzl.Compute(null!));
        Assert.Throws<ArgumentException>(() => MinimumEnclosingCircleWelzl.Compute(new List<Point2D>()));
    }
}
