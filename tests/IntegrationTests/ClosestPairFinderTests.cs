using System;
using System.Linq;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class ClosestPairFinderTests
{
    [Fact]
    public void Find_TwoPoints_DistanceIsExact()
    {
        var r = ClosestPairFinder.Find(new[] { new Point2D(0, 0), new Point2D(3, 4) });
        Assert.Equal(5.0, r.Distance, 9);
    }

    [Fact]
    public void Find_MatchesBruteForce()
    {
        var rnd = new Random(42);
        var pts = Enumerable.Range(0, 60)
            .Select(_ => new Point2D(rnd.NextDouble() * 100, rnd.NextDouble() * 100))
            .ToArray();
        var r = ClosestPairFinder.Find(pts);
        double brute = double.PositiveInfinity;
        for (int i = 0; i < pts.Length; i++)
            for (int j = i + 1; j < pts.Length; j++)
            {
                double dx = pts[i].X - pts[j].X, dy = pts[i].Y - pts[j].Y;
                double d = Math.Sqrt(dx * dx + dy * dy);
                if (d < brute) brute = d;
            }
        Assert.Equal(brute, r.Distance, 9);
    }

    [Fact]
    public void Find_DuplicatePoints_DistanceZero()
    {
        var r = ClosestPairFinder.Find(new[]
        {
            new Point2D(0, 0), new Point2D(0, 0), new Point2D(10, 10),
        });
        Assert.Equal(0.0, r.Distance, 9);
    }

    [Fact]
    public void Find_GridPoints_AdjacentClosest()
    {
        var pts = new[]
        {
            new Point2D(0, 0), new Point2D(1, 0), new Point2D(0, 1), new Point2D(5, 5),
        };
        var r = ClosestPairFinder.Find(pts);
        Assert.Equal(1.0, r.Distance, 9);
    }

    [Fact]
    public void Find_ThreePoints_BruteRouteWorks()
    {
        var pts = new[] { new Point2D(0, 0), new Point2D(10, 0), new Point2D(20, 0) };
        var r = ClosestPairFinder.Find(pts);
        Assert.Equal(10.0, r.Distance, 9);
    }

    [Fact]
    public void Find_StripCase_HandledByMergeStep()
    {
        // Closest pair straddles the dividing line.
        var pts = new[]
        {
            new Point2D(0, 0), new Point2D(10, 10),
            new Point2D(4.99, 5), new Point2D(5.01, 5),
            new Point2D(20, 0),
        };
        var r = ClosestPairFinder.Find(pts);
        Assert.Equal(0.02, r.Distance, 9);
    }

    [Fact]
    public void Find_OnePointThrows()
    {
        Assert.Throws<ArgumentException>(() => ClosestPairFinder.Find(new[] { new Point2D(0, 0) }));
    }

    [Fact]
    public void Find_NullThrows()
    {
        Assert.Throws<ArgumentNullException>(() => ClosestPairFinder.Find(null!));
    }

    [Fact]
    public void Find_PairIsFromInput()
    {
        var pts = new[] { new Point2D(0, 0), new Point2D(0.1, 0), new Point2D(5, 5) };
        var r = ClosestPairFinder.Find(pts);
        Assert.Contains(r.A, pts);
        Assert.Contains(r.B, pts);
    }

    [Fact]
    public void Find_ReasonContainsNamespace()
    {
        var r = ClosestPairFinder.Find(new[] { new Point2D(0, 0), new Point2D(1, 0) });
        Assert.Contains("VL.cog.closestpair", r.Reason);
    }
}
