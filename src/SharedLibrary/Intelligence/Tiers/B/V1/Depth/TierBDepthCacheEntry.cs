// Bharat Cinema OS Â· E2.B2 â€” Tier B depth cache entry.

using System.Collections.Immutable;

namespace SharedLibrary.Intelligence.Tiers.B.V1.Depth;

public sealed record TierBDepthCacheEntry(
    string RequestHashBlake2b,
    TierBDepthReceipt Receipt,
    ImmutableArray<byte> DepthBytes);
