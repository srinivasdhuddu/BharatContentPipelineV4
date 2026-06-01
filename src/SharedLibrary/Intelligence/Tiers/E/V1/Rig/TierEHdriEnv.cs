// Bharat Cinema OS · E5.H4 — Tier-E HDRI environment.
//
// HDRI mandatory for path tracing (Cycles).

namespace SharedLibrary.Intelligence.Tiers.E.V1.Rig;

public sealed record TierEHdriEnv(
    string HdriTag,
    long RotationMicroRad,
    long ExposureMicroEv);
