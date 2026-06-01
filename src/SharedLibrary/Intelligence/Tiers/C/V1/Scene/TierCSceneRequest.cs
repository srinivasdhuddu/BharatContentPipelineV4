// Bharat Cinema OS Â· E3.C1 â€” Tier C scene request v1.
//
// Tier C real surface: cinematic frames (Blender EEVEE class
// renderer). The scene request schema for a deterministic
// EEVEE render. Honest scope: schema + signer only; live
// Blender EEVEE rendering gated behind RUN_TIER_C_REAL_LIVE=1
// and deferred to operator-boundary work in later sub-phases.

namespace SharedLibrary.Intelligence.Tiers.C.V1.Scene;

public sealed record TierCSceneRequest(
    string Schema,
    string ShotId,
    string SceneId,
    long Seed,
    string RendererTag,
    int WidthPx,
    int HeightPx,
    int FrameCount,
    int FrameRate,
    string RequestHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.tier.c.real.scene.request.v1";
}
