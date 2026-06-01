// Bharat Cinema OS Â· E2.B4 â€” Tier B 2.5D plane.

namespace SharedLibrary.Intelligence.Tiers.B.V1.Camera;

public sealed record TierBPlane(
    int Index,
    int DepthMin,
    int DepthMax,
    long ZMicro);
