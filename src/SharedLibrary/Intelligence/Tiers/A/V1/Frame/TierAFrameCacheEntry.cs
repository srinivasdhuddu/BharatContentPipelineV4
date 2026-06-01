// Bharat Cinema OS Â· E1.T2 â€” Tier A frame cache entry.
//
// One entry per signed (request, receipt, frame-bytes) tuple. Pure
// data; integrity enforced by TierAFrameCache on Store/TryLookup.

using System.Collections.Immutable;

namespace SharedLibrary.Intelligence.Tiers.A.V1.Frame;

public sealed record TierAFrameCacheEntry(
    string RequestHashBlake2b,
    TierAFrameReceipt Receipt,
    ImmutableArray<byte> FrameBytes);
