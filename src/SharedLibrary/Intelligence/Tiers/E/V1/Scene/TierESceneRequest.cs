// Bharat Cinema OS · E5.H1 — Tier-E scene request v1.
//
// Tier-E real surface: hero shot (Blender Cycles path-traced).
// Honest scope: schema + signer only; live Cycles rendering
// gated behind RUN_TIER_E_REAL_LIVE=1 and deferred to
// operator-boundary work in later sub-phases.

namespace SharedLibrary.Intelligence.Tiers.E.V1.Scene;

public sealed record TierESceneRequest(
    string Schema,
    string ShotId,
    string SceneId,
    long Seed,
    string RendererTag,
    int WidthPx,
    int HeightPx,
    int FrameCount,
    int FrameRate,
    int SampleCount,
    int MaxBounces,
    string RequestHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.tier.e.real.scene.request.v1";
}
