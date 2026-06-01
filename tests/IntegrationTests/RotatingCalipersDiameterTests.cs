using System;
using System.Collections.Generic;
using System.Linq;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class RotatingCalipersDiameterTests
{
    [Fact]
    public void Square_Diameter_IsTheDiagonal()
    {
        var pts = new List<Point2D> { new(0, 0), new(1, 0), new(1, 1), new(0, 1) };
        var d = RotatingCalipersDiameter.Compute(pts);
        Assert.Equal(Math.Sqrt(2), d.Distance, 9);
    }

    [Fact]
    public void TwoPoints_Diameter_IsTheirDistance()
    {
        var pts = new List<Point2D> { new(0, 0), new(3, 4) };
        var d = RotatingCalipersDiameter.Compute(pts);
        Assert.Equal(5, d.Distance, 12);
    }

    [Fact]
    public void Random_DiameterMatchesBruteForce()
    {
        var rng = new Random(13);
        var pts = Enumerable.Range(0, 60)
            .Select(_ => new Point2D(rng.NextDouble() * 200, rng.NextDouble() * 200))
            .ToList();
        var d = RotatingCalipersDiameter.Compute(pts);

        double brute = 0;
        for (int i = 0; i < pts.Count; i++)
            for (int j = i + 1; j < pts.Count; j++)
            {
                double dx = pts[i].X - pts[j].X, dy = pts[i].Y - pts[j].Y;
                double dd = Math.Sqrt(dx * dx + dy * dy);
                if (dd > brute) brute = dd;
            }
        Assert.Equal(brute, d.Distance, 9);
    }

    [Fact]
    public void Compute_Validates_Inputs()
    {
        Assert.Throws<ArgumentNullException>(() => RotatingCalipersDiameter.Compute(null!));
        Assert.Throws<ArgumentException>(() => RotatingCalipersDiameter.Compute(new List<Point2D>()));
    }
}
