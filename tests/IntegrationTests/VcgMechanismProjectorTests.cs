using System;
using System.Linq;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class VcgMechanismProjectorTests
{
    [Fact]
    public void Allocate_KEqualsOne_MatchesVickrey()
    {
        var r = VcgMechanismProjector.Allocate(new[]
        {
            new Bid("a", 10), new Bid("b", 7), new Bid("c", 5),
        }, items: 1);
        Assert.Single(r.Winners);
        Assert.Equal("a", r.Winners[0].BidderId);
        Assert.Equal(7, r.ClearingPricePerWinner);
    }

    [Fact]
    public void Allocate_KItems_TopKWinAtKPlusOnePrice()
    {
        // Bids: 10,8,6,4,2; K=2 -> winners pay 6 each.
        var r = VcgMechanismProjector.Allocate(new[]
        {
            new Bid("a", 10), new Bid("b", 8), new Bid("c", 6), new Bid("d", 4), new Bid("e", 2),
        }, items: 2);
        Assert.Equal(2, r.Winners.Count);
        Assert.Equal(6, r.ClearingPricePerWinner);
        Assert.Equal(12, r.TotalRevenue);
    }

    [Fact]
    public void Allocate_AllItems_PriceIsZero()
    {
        // K = N: no losers, externality = 0.
        var r = VcgMechanismProjector.Allocate(new[]
        {
            new Bid("a", 10), new Bid("b", 8),
        }, items: 2);
        Assert.Equal(0, r.ClearingPricePerWinner);
        Assert.Equal(0, r.TotalRevenue);
    }

    [Fact]
    public void Allocate_WelfareEqualsSumOfWinningBids()
    {
        var r = VcgMechanismProjector.Allocate(new[]
        {
            new Bid("a", 10), new Bid("b", 9), new Bid("c", 1),
        }, items: 2);
        Assert.Equal(19, r.SocialWelfare);
    }

    [Fact]
    public void Allocate_TiesBrokenByBidderId()
    {
        var r = VcgMechanismProjector.Allocate(new[]
        {
            new Bid("zeta", 10), new Bid("alpha", 10), new Bid("beta", 5),
        }, items: 1);
        Assert.Equal("alpha", r.Winners[0].BidderId);
    }

    [Fact]
    public void Allocate_RevenueIsKTimesPrice()
    {
        var r = VcgMechanismProjector.Allocate(new[]
        {
            new Bid("a", 10), new Bid("b", 8), new Bid("c", 6), new Bid("d", 4),
        }, items: 3);
        Assert.Equal(3 * r.ClearingPricePerWinner, r.TotalRevenue);
    }

    [Fact]
    public void Allocate_TooManyItems_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            VcgMechanismProjector.Allocate(new[] { new Bid("a", 1) }, items: 5));
    }

    [Fact]
    public void Allocate_ZeroItems_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            VcgMechanismProjector.Allocate(new[] { new Bid("a", 1) }, items: 0));
    }

    [Fact]
    public void Allocate_EmptyBids_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            VcgMechanismProjector.Allocate(Array.Empty<Bid>(), items: 1));
    }

    [Fact]
    public void Allocate_AwardPaymentsConsistent()
    {
        var r = VcgMechanismProjector.Allocate(new[]
        {
            new Bid("a", 10), new Bid("b", 7), new Bid("c", 4),
        }, items: 2);
        Assert.All(r.Winners, w => Assert.Equal(r.ClearingPricePerWinner, w.Payment));
        Assert.True(r.Winners.All(w => w.Bid >= w.Payment));
    }
}
