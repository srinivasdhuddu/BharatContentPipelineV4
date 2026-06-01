// Bharat Cinema OS Â· E3.C3 â€” Tier C frame production result.

using System.Collections.Immutable;

namespace SharedLibrary.Intelligence.Tiers.C.V1.Scene;

public sealed record TierCFrameProduction(
    TierCFrameReceipt SignedReceipt,
    ImmutableArray<byte> FrameBytes);
