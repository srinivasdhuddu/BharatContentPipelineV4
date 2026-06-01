// Bharat Cinema OS · E4.D3 — Tier-D image production envelope.

using System.Collections.Immutable;

namespace SharedLibrary.Intelligence.Tiers.D.V1.Image;

public sealed record TierDImageProduction(
    TierDImageReceipt SignedReceipt,
    ImmutableArray<byte> ImageBytes);
