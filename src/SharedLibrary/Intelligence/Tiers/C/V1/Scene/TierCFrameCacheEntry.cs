// Bharat Cinema OS Â· E3.C2 â€” Tier C frame cache entry.

using System.Collections.Immutable;

namespace SharedLibrary.Intelligence.Tiers.C.V1.Scene;

public sealed record TierCFrameCacheEntry(
    string RequestHashBlake2b,
    int FrameIndex,
    TierCFrameReceipt Receipt,
    ImmutableArray<byte> FrameBytes);
