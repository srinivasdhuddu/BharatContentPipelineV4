// Bharat Cinema OS - SceneComposer §3.3b.
//
// Per-character beat blocking input. AnchorXCm / AnchorYCm are
// already-laid-out world-frame anchors decided upstream by the
// beat planner (UPC RigCurves carries the same information by
// reference); the composer's job is NOT to invent blocking, only
// to (a) foot-IK each character to the env ground plane and
// (b) place camera + lights with respect to the blocking.
//
// Reason-trace Ns = "rcos.scene".

namespace SharedLibrary.Intelligence.Pae.V1;

public sealed record SceneBlocking(
    string Role,
    string AssetRequestHashBlake2b,
    int AnchorXCm,
    int AnchorYCm,
    int FacingDegZ);
