using System;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class SecondPriceAuctionTests
{
    [Fact]
    public void Run_WinnerPaysSecondHighest()
    {
        var r = SecondPriceAuction.Run(new[]
        {
            new Bid("alice", 10), new Bid("bob", 7), new Bid("carol", 5),
        });
        Assert.Equal("alice", r.WinnerBidderId);
        Assert.Equal(7, r.ClearingPrice);
        Assert.True(r.ReserveMet);
    }

    [Fact]
    public void Run_TieBrokenByLowestId()
    {
        var r = SecondPriceAuction.Run(new[]
        {
            new Bid("zeta", 10), new Bid("alpha", 10), new Bid("beta", 5),
        });
        Assert.Equal("alpha", r.WinnerBidderId);
        Assert.Equal(10, r.ClearingPrice);
    }

    [Fact]
    public void Run_SingleBidder_PaysReserve()
    {
        var r = SecondPriceAuction.Run(new[] { new Bid("solo", 10) }, reservePrice: 3);
        Assert.Equal("solo", r.WinnerBidderId);
        Assert.Equal(3, r.ClearingPrice);
    }

    [Fact]
    public void Run_BelowReserve_NoWinner()
    {
        var r = SecondPriceAuction.Run(new[] { new Bid("a", 5) }, reservePrice: 10);
        Assert.Null(r.WinnerBidderId);
        Assert.False(r.ReserveMet);
    }

    [Fact]
    public void Run_SecondBelowReserve_PaysReserve()
    {
        var r = SecondPriceAuction.Run(new[]
        {
            new Bid("a", 10), new Bid("b", 2),
        }, reservePrice: 5);
        Assert.Equal("a", r.WinnerBidderId);
        Assert.Equal(5, r.ClearingPrice);
    }

    [Fact]
    public void Run_TruthfulnessProperty_HighestWinsRegardlessOfShade()
    {
        // Whether bob bids 6 or 7 below alice (10), alice always wins paying max(bob, reserve).
        var r1 = SecondPriceAuction.Run(new[] { new Bid("alice", 10), new Bid("bob", 6) });
        var r2 = SecondPriceAuction.Run(new[] { new Bid("alice", 10), new Bid("bob", 7) });
        Assert.Equal("alice", r1.WinnerBidderId);
        Assert.Equal("alice", r2.WinnerBidderId);
        Assert.Equal(6, r1.ClearingPrice);
        Assert.Equal(7, r2.ClearingPrice);
    }

    [Fact]
    public void Run_EmptyBids_Throws()
    {
        Assert.Throws<ArgumentException>(() => SecondPriceAuction.Run(Array.Empty<Bid>()));
    }

    [Fact]
    public void Run_NullBids_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => SecondPriceAuction.Run(null!));
    }

    [Fact]
    public void Bid_NegativeAmount_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Bid("a", -1));
    }

    [Fact]
    public void Bid_BlankBidder_Throws()
    {
        Assert.Throws<ArgumentException>(() => new Bid(" ", 1));
    }
}
