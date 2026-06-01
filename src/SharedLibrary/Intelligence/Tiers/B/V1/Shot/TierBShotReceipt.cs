// Bharat Cinema OS Â· E2.B5 â€” Tier B shot receipt.

namespace SharedLibrary.Intelligence.Tiers.B.V1.Shot;

public sealed record TierBShotReceipt(
    string Schema,
    string ShotId,
    string DepthReceiptHashBlake2b,
    string CameraReceiptHashBlake2b,
    string VoiceReceiptHashBlake2b,
    string MusicCompositionReceiptHashBlake2b,
    string ReceiptHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.tier.b.real.shot.receipt.v1";
}
