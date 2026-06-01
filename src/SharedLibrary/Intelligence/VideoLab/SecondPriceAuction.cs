using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

/// <summary>
/// Sealed-bid second-price (Vickrey) auction projector for a single indivisible item.
/// Highest bidder wins and pays the second-highest bid - dominant strategy is to
/// bid one's true value, hence Vickrey is incentive-compatible. Ties are broken
/// deterministically by lexicographic bidder id (lowest id wins). Pure projection.
/// </summary>
public static class SecondPriceAuction
{
    private const string Ns = "VL.cog.vickrey";

    public static SecondPriceReport Run(IReadOnlyList<Bid> bids, double reservePrice = 0.0)
    {
        ArgumentNullException.ThrowIfNull(bids);
        if (bids.Count == 0)
            throw new ArgumentException("Bids must be non-empty.", nameof(bids));
        if (reservePrice < 0 || double.IsNaN(reservePrice) || double.IsInfinity(reservePrice))
            throw new ArgumentOutOfRangeException(nameof(reservePrice));

        // Sort by amount desc, ties by bidder id asc.
        var ordered = bids.OrderByDescending(b => b.Amount).ThenBy(b => b.BidderId, StringComparer.Ordinal).ToList();

        var top = ordered[0];
        if (top.Amount < reservePrice)
        {
            return new SecondPriceReport(
                WinnerBidderId: null,
                ClearingPrice: 0.0,
                HighestBid: top.Amount,
                SecondHighestBid: ordered.Count > 1 ? ordered[1].Amount : 0.0,
                ReserveMet: false,
                Reason: $"{Ns}: bidders={bids.Count} top={top.Amount:F4} reserve={reservePrice:F4} not_met");
        }

        var second = ordered.Count > 1 ? ordered[1].Amount : reservePrice;
        var clearing = Math.Max(second, reservePrice);

        var reason = $"{Ns}: bidders={bids.Count} winner={top.BidderId} " +
                     $"clearing={clearing:F4} top={top.Amount:F4} second={second:F4}";
        return new SecondPriceReport(top.BidderId, clearing, top.Amount, second, true, reason);
    }
}

public sealed record Bid(string BidderId, double Amount)
{
    public string BidderId { get; init; } = !string.IsNullOrWhiteSpace(BidderId)
        ? BidderId
        : throw new ArgumentException("BidderId must be non-blank.", nameof(BidderId));

    public double Amount { get; init; } = Amount >= 0 && !double.IsNaN(Amount) && !double.IsInfinity(Amount)
        ? Amount
        : throw new ArgumentOutOfRangeException(nameof(Amount), "Amount must be a finite non-negative number.");
}

public sealed record SecondPriceReport(
    string? WinnerBidderId,
    double ClearingPrice,
    double HighestBid,
    double SecondHighestBid,
    bool ReserveMet,
    string Reason);
