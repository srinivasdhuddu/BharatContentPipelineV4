// Bharat Cinema OS Â· E1.T3 â€” Tier A frame production result.

using System.Collections.Immutable;

namespace SharedLibrary.Intelligence.Tiers.A.V1.Frame;

public sealed record TierAFrameProduction(
    TierAFrameReceipt SignedReceipt,
    ImmutableArray<byte> FrameBytes);
