using System;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class FirstPriceAuctionTests
{
    [Fact]
    public void Run_WinnerPaysOwnBid()
    {
        var r = FirstPriceAuction.Run(new[]
        {
            new Bid("alice", 10), new Bid("bob", 7),
        });
        Assert.Equal("alice", r.WinnerBidderId);
        Assert.Equal(10, r.Payment);
    }

    [Fact]
    public void Run_TieBrokenByLowestId()
    {
        var r = FirstPriceAuction.Run(new[]
        {
            new Bid("zeta", 5), new Bid("alpha", 5),
        });
        Assert.Equal("alpha", r.WinnerBidderId);
    }

    [Fact]
    public void Run_BelowReserve_NoWinner()
    {
        var r = FirstPriceAuction.Run(new[] { new Bid("a", 1) }, reservePrice: 5);
        Assert.Null(r.WinnerBidderId);
        Assert.False(r.ReserveMet);
    }

    [Fact]
    public void Run_AtReserve_Wins()
    {
        var r = FirstPriceAuction.Run(new[] { new Bid("a", 5) }, reservePrice: 5);
        Assert.Equal("a", r.WinnerBidderId);
        Assert.Equal(5, r.Payment);
    }

    [Fact]
    public void Run_SingleBidder_PaysOwnBid()
    {
        var r = FirstPriceAuction.Run(new[] { new Bid("solo", 9) });
        Assert.Equal(9, r.Payment);
    }

    [Fact]
    public void Run_RevenueDifference_VersusVickrey()
    {
        // First-price revenue >= second-price revenue when bids reflect same values.
        var bids = new[] { new Bid("a", 10), new Bid("b", 7) };
        var fp = FirstPriceAuction.Run(bids);
        var sp = SecondPriceAuction.Run(bids);
        Assert.True(fp.Payment >= sp.ClearingPrice);
    }

    [Fact]
    public void Run_EmptyBids_Throws()
    {
        Assert.Throws<ArgumentException>(() => FirstPriceAuction.Run(Array.Empty<Bid>()));
    }

    [Fact]
    public void Run_NullBids_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => FirstPriceAuction.Run(null!));
    }

    [Fact]
    public void Run_NegativeReserve_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            FirstPriceAuction.Run(new[] { new Bid("a", 1) }, reservePrice: -1));
    }

    [Fact]
    public void Run_ReasonContainsNamespace()
    {
        var r = FirstPriceAuction.Run(new[] { new Bid("a", 1) });
        Assert.Contains("VL.cog.firstprice", r.Reason);
    }
}
