using System;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class SegmentIntersectorTests
{
    [Fact]
    public void Test_ProperCrossing()
    {
        var s = new Segment2D(new Point2D(0, 0), new Point2D(2, 2));
        var t = new Segment2D(new Point2D(0, 2), new Point2D(2, 0));
        var r = SegmentIntersector.Test(s, t);
        Assert.True(r.Intersects);
        Assert.False(r.Collinear);
    }

    [Fact]
    public void Test_Disjoint()
    {
        var s = new Segment2D(new Point2D(0, 0), new Point2D(1, 0));
        var t = new Segment2D(new Point2D(0, 1), new Point2D(1, 1));
        Assert.False(SegmentIntersector.Test(s, t).Intersects);
    }

    [Fact]
    public void Test_TouchingAtEndpoint()
    {
        var s = new Segment2D(new Point2D(0, 0), new Point2D(1, 1));
        var t = new Segment2D(new Point2D(1, 1), new Point2D(2, 0));
        Assert.True(SegmentIntersector.Test(s, t).Intersects);
    }

    [Fact]
    public void Test_CollinearOverlap()
    {
        var s = new Segment2D(new Point2D(0, 0), new Point2D(2, 0));
        var t = new Segment2D(new Point2D(1, 0), new Point2D(3, 0));
        var r = SegmentIntersector.Test(s, t);
        Assert.True(r.Intersects);
        Assert.True(r.Collinear);
    }

    [Fact]
    public void Test_CollinearDisjoint()
    {
        var s = new Segment2D(new Point2D(0, 0), new Point2D(1, 0));
        var t = new Segment2D(new Point2D(2, 0), new Point2D(3, 0));
        Assert.False(SegmentIntersector.Test(s, t).Intersects);
    }

    [Fact]
    public void Test_TShapedTouch()
    {
        var s = new Segment2D(new Point2D(0, 0), new Point2D(2, 0));
        var t = new Segment2D(new Point2D(1, 0), new Point2D(1, 2));
        Assert.True(SegmentIntersector.Test(s, t).Intersects);
    }

    [Fact]
    public void Test_ParallelNonCollinear()
    {
        var s = new Segment2D(new Point2D(0, 0), new Point2D(2, 0));
        var t = new Segment2D(new Point2D(0, 1), new Point2D(2, 1));
        Assert.False(SegmentIntersector.Test(s, t).Intersects);
    }

    [Fact]
    public void Test_NullThrows()
    {
        Assert.Throws<ArgumentNullException>(() =>
            SegmentIntersector.Test(null!, new Segment2D(new Point2D(0, 0), new Point2D(1, 1))));
    }

    [Fact]
    public void Test_ReasonContainsNamespace()
    {
        var s = new Segment2D(new Point2D(0, 0), new Point2D(2, 2));
        var t = new Segment2D(new Point2D(0, 2), new Point2D(2, 0));
        Assert.Contains("VL.cog.segint", SegmentIntersector.Test(s, t).Reason);
    }

    [Fact]
    public void Test_NullSegmentEndpoint_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => new Segment2D(null!, new Point2D(0, 0)));
    }
}
