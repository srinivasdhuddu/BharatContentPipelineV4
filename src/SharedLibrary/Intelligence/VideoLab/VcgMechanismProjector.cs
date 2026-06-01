using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

/// <summary>
/// VCG (Vickrey-Clarke-Groves) mechanism for assignment of K identical items
/// to N bidders, each demanding at most one item. Allocation maximises
/// reported welfare (top K bids win); each winner i pays the (K+1)-th highest
/// bid among bidders other than i - the externality their presence imposes.
/// For K=1 this collapses to second-price. Truthful in dominant strategies.
/// Pure projection.
/// </summary>
public static class VcgMechanismProjector
{
    private const string Ns = "VL.cog.vcg";

    public static VcgReport Allocate(IReadOnlyList<Bid> bids, int items)
    {
        ArgumentNullException.ThrowIfNull(bids);
        if (bids.Count == 0)
            throw new ArgumentException("Bids must be non-empty.", nameof(bids));
        if (items <= 0)
            throw new ArgumentOutOfRangeException(nameof(items), "items must be > 0.");
        if (items > bids.Count)
            throw new ArgumentOutOfRangeException(nameof(items), "items cannot exceed bidder count.");

        var ordered = bids
            .OrderByDescending(b => b.Amount)
            .ThenBy(b => b.BidderId, StringComparer.Ordinal)
            .ToList();

        var winners = new List<VcgAward>(items);
        var winnerSet = new HashSet<string>();
        for (var i = 0; i < items; i++) winnerSet.Add(ordered[i].BidderId);

        // Externality price: for each winner i, the (K)-th highest among bids excluding i.
        // Equivalently, the (K+1)-th highest if i is among top K, the K-th otherwise.
        // Since every winner is in top K, the price for winner-i is bid index K (0-based)
        // of the full sorted list.
        var pricePerWinner = ordered.Count > items ? ordered[items].Amount : 0.0;

        double totalRevenue = 0;
        double socialWelfare = 0;
        foreach (var b in ordered.Take(items))
        {
            winners.Add(new VcgAward(b.BidderId, b.Amount, pricePerWinner));
            totalRevenue += pricePerWinner;
            socialWelfare += b.Amount;
        }

        var reason = $"{Ns}: bidders={bids.Count} items={items} " +
                     $"clearing_per_winner={pricePerWinner:F4} revenue={totalRevenue:F4} " +
                     $"welfare={socialWelfare:F4}";
        return new VcgReport(winners, pricePerWinner, totalRevenue, socialWelfare, reason);
    }
}

public sealed record VcgAward(string BidderId, double Bid, double Payment);

public sealed record VcgReport(
    IReadOnlyList<VcgAward> Winners,
    double ClearingPricePerWinner,
    double TotalRevenue,
    double SocialWelfare,
    string Reason);
