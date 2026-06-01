// Bharat Cinema OS · E5.H4 — Tier-E rig receipt v1.

using System.Collections.Immutable;

namespace SharedLibrary.Intelligence.Tiers.E.V1.Rig;

public sealed record TierERigReceipt(
    string Schema,
    string SceneRequestHashBlake2b,
    string ShotId,
    ImmutableArray<TierELight> Lights,
    TierECameraRig Camera,
    TierEHdriEnv Hdri,
    string ReceiptHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.tier.e.real.rig.receipt.v1";
}
