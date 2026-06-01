// Bharat Cinema OS Â· E3.C4 â€” Tier C camera rig primitive.

namespace SharedLibrary.Intelligence.Tiers.C.V1.Rig;

public sealed record TierCCameraRig(
    long PosXMicro,
    long PosYMicro,
    long PosZMicro,
    long YawMicro,
    long PitchMicro,
    long RollMicro,
    long FovDegMicro);
