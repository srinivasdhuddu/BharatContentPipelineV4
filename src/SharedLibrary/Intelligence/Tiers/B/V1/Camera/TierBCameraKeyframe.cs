// Bharat Cinema OS Â· E2.B4 â€” Tier B camera keyframe (microunits for determinism).

namespace SharedLibrary.Intelligence.Tiers.B.V1.Camera;

public sealed record TierBCameraKeyframe(
    int TMsec,
    long PosXMicro,
    long PosYMicro,
    long PosZMicro,
    long YawMicro,
    long PitchMicro,
    long RollMicro);
