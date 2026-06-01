// Bharat Cinema OS · E5.H4 — Tier-E light primitive.

namespace SharedLibrary.Intelligence.Tiers.E.V1.Rig;

public sealed record TierELight(
    int Index,
    string KindTag,
    long PosXMicro,
    long PosYMicro,
    long PosZMicro,
    int ColorR,
    int ColorG,
    int ColorB,
    long IntensityMicro);
