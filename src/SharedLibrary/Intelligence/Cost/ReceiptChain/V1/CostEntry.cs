// Bharat Cinema OS · Tier 2.9 · CostEntry.
//
// Per-stage cost entry. Carries USD amount in micro-units (1e-6 USD
// per micro) so we never store floating-point cost — the receipt is
// canonical-JSON-stable. Sealed primary-ctor only.

namespace SharedLibrary.Intelligence.Cost.ReceiptChain.V1;

public sealed record CostEntry(
    string Category,
    string ServiceName,
    string UnitType,
    long   UnitsCount,
    long   AmountMicroUsd)
{
    public const string SchemaTag = "cinema.cost.receipt-chain.entry.v1";

    public const long MicroUsdPerUsd = 1_000_000L;
}
