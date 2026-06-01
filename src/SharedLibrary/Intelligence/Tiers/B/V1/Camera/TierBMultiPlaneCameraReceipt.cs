// Bharat Cinema OS Â· E2.B4 â€” Tier B multi-plane camera receipt.

using System.Collections.Immutable;

namespace SharedLibrary.Intelligence.Tiers.B.V1.Camera;

public sealed record TierBMultiPlaneCameraReceipt(
    string Schema,
    string ShotId,
    string DepthReceiptHashBlake2b,
    ImmutableArray<TierBPlane> Planes,
    ImmutableArray<TierBCameraKeyframe> Keyframes,
    string ReceiptHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.tier.b.real.camera.receipt.v1";
}
