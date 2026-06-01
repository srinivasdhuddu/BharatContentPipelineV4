// Bharat Cinema OS Â· E3.C4 â€” Tier C rig receipt v1.

using System.Collections.Immutable;

namespace SharedLibrary.Intelligence.Tiers.C.V1.Rig;

public sealed record TierCRigReceipt(
    string Schema,
    string SceneRequestHashBlake2b,
    string ShotId,
    ImmutableArray<TierCLight> Lights,
    TierCCameraRig Camera,
    string ReceiptHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.tier.c.real.rig.receipt.v1";
}
