using System;
using System.Collections.Generic;
using System.Linq;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class KdTreeNearestNeighbourTests
{
    [Fact]
    public void Build_And_Query_FindsNearest_AgainstBruteForce()
    {
        var rng = new Random(7);
        var pts = Enumerable.Range(0, 100)
            .Select(_ => new Point2D(rng.NextDouble() * 1000, rng.NextDouble() * 1000))
            .ToList();
        var tree = KdTreeNearestNeighbour.Build(pts);

        for (int t = 0; t < 30; t++)
        {
            var q = new Point2D(rng.NextDouble() * 1000, rng.NextDouble() * 1000);
            var kd = KdTreeNearestNeighbour.NearestNeighbour(tree, q);

            int bestIdx = -1; double bestSq = double.PositiveInfinity;
            for (int i = 0; i < pts.Count; i++)
            {
                double dx = pts[i].X - q.X, dy = pts[i].Y - q.Y;
                double d2 = dx * dx + dy * dy;
                if (d2 < bestSq) { bestSq = d2; bestIdx = i; }
            }
            Assert.Equal(Math.Sqrt(bestSq), kd.Distance, 9);
            // Index may differ if ties, but distance must equal.
        }
    }

    [Fact]
    public void Query_OnSinglePoint_ReturnsThatPoint_WithExactDistance()
    {
        var pts = new List<Point2D> { new(3, 4) };
        var tree = KdTreeNearestNeighbour.Build(pts);
        var r = KdTreeNearestNeighbour.NearestNeighbour(tree, new Point2D(0, 0));
        Assert.Equal(0, r.Index);
        Assert.Equal(5.0, r.Distance, 12);
    }

    [Fact]
    public void Build_Validates_Inputs()
    {
        Assert.Throws<ArgumentNullException>(() => KdTreeNearestNeighbour.Build(null!));
        Assert.Throws<ArgumentException>(() => KdTreeNearestNeighbour.Build(new List<Point2D>()));
    }

    [Fact]
    public void NearestNeighbour_Validates_Inputs()
    {
        var tree = KdTreeNearestNeighbour.Build(new List<Point2D> { new(0, 0) });
        Assert.Throws<ArgumentNullException>(() => KdTreeNearestNeighbour.NearestNeighbour(null!, new Point2D(0, 0)));
        Assert.Throws<ArgumentNullException>(() => KdTreeNearestNeighbour.NearestNeighbour(tree, null!));
    }
}
