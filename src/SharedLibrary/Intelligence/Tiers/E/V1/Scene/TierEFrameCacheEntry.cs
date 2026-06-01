// Bharat Cinema OS · E5.H2 — Tier-E frame cache entry.

using System.Collections.Immutable;

namespace SharedLibrary.Intelligence.Tiers.E.V1.Scene;

public sealed record TierEFrameCacheEntry(
    string RequestHashBlake2b,
    int FrameIndex,
    TierEFrameReceipt Receipt,
    ImmutableArray<byte> FrameBytes);
