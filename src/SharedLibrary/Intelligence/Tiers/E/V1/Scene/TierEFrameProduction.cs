// Bharat Cinema OS · E5.H3 — Tier-E frame production.

using System.Collections.Immutable;

namespace SharedLibrary.Intelligence.Tiers.E.V1.Scene;

public sealed record TierEFrameProduction(
    TierEFrameReceipt SignedReceipt,
    ImmutableArray<byte> FrameBytes);
