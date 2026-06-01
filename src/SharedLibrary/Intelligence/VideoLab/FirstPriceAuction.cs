using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

/// <summary>
/// Sealed-bid first-price auction projector. Highest bidder wins and pays
/// their own bid. Not truthful (bidders shade below their true value), but a
/// canonical revenue-comparison baseline against Vickrey. Ties broken by
/// lexicographic bidder id ascending. Pure projection.
/// </summary>
public static class FirstPriceAuction
{
    private const string Ns = "VL.cog.firstprice";

    public static FirstPriceReport Run(IReadOnlyList<Bid> bids, double reservePrice = 0.0)
    {
        ArgumentNullException.ThrowIfNull(bids);
        if (bids.Count == 0)
            throw new ArgumentException("Bids must be non-empty.", nameof(bids));
        if (reservePrice < 0 || double.IsNaN(reservePrice) || double.IsInfinity(reservePrice))
            throw new ArgumentOutOfRangeException(nameof(reservePrice));

        var ordered = bids.OrderByDescending(b => b.Amount).ThenBy(b => b.BidderId, StringComparer.Ordinal).ToList();
        var top = ordered[0];

        if (top.Amount < reservePrice)
        {
            return new FirstPriceReport(
                WinnerBidderId: null,
                Payment: 0.0,
                HighestBid: top.Amount,
                ReserveMet: false,
                Reason: $"{Ns}: bidders={bids.Count} top={top.Amount:F4} reserve={reservePrice:F4} not_met");
        }

        var reason = $"{Ns}: bidders={bids.Count} winner={top.BidderId} " +
                     $"payment={top.Amount:F4} reserve={reservePrice:F4}";
        return new FirstPriceReport(top.BidderId, top.Amount, top.Amount, true, reason);
    }
}

public sealed record FirstPriceReport(
    string? WinnerBidderId,
    double Payment,
    double HighestBid,
    bool ReserveMet,
    string Reason);
