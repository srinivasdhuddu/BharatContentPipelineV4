// Bharat Cinema OS · E4.D1 — Tier-D image request (signed).
//
// Schema v1 for a Tier-D ComfyUI/SDXL image generation request.
// Signed via TierDImageRequestSigner. GuidanceMicro is microunit
// fixed-point (long) to keep canonical JSON deterministic.

namespace SharedLibrary.Intelligence.Tiers.D.V1.Image;

public sealed record TierDImageRequest(
    string Schema,
    string ShotId,
    string PanelId,
    string Prompt,
    string NegativePrompt,
    long Seed,
    string ModelTag,
    int WidthPx,
    int HeightPx,
    int StepCount,
    long GuidanceMicro,
    string RequestHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.tier.d.real.image.request.v1";
}
