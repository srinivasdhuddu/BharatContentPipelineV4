// Bharat Cinema OS · E4.D2 — Tier-D image cache entry.

using System.Collections.Immutable;

namespace SharedLibrary.Intelligence.Tiers.D.V1.Image;

public sealed record TierDImageCacheEntry(
    string RequestHashBlake2b,
    TierDImageReceipt Receipt,
    ImmutableArray<byte> ImageBytes);
