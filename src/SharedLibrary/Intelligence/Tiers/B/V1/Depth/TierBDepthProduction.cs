// Bharat Cinema OS Â· E2.B3 â€” Tier B depth production result.

using System.Collections.Immutable;

namespace SharedLibrary.Intelligence.Tiers.B.V1.Depth;

public sealed record TierBDepthProduction(
    TierBDepthReceipt SignedReceipt,
    ImmutableArray<byte> DepthBytes);
