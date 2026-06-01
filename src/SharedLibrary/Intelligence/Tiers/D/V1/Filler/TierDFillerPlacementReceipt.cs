// Bharat Cinema OS · E4.D4 — Tier-D filler placement receipt v1.

using System.Collections.Immutable;

namespace SharedLibrary.Intelligence.Tiers.D.V1.Filler;

public sealed record TierDFillerPlacementReceipt(
    string Schema,
    string ShotId,
    ImmutableArray<TierDFillerPanel> Panels,
    string ReceiptHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.tier.d.real.filler.receipt.v1";
}
