// Bharat Cinema OS · E5.H4 — Tier-E camera rig primitive.

namespace SharedLibrary.Intelligence.Tiers.E.V1.Rig;

public sealed record TierECameraRig(
    long PosXMicro,
    long PosYMicro,
    long PosZMicro,
    long YawMicro,
    long PitchMicro,
    long RollMicro,
    long FovDegMicro);
