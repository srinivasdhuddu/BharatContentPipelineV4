// Bharat Cinema OS Â· E3.C5 â€” Tier C shot receipt v1.

namespace SharedLibrary.Intelligence.Tiers.C.V1.Shot;

public sealed record TierCShotReceipt(
    string Schema,
    string ShotId,
    string SceneRequestHashBlake2b,
    string RigReceiptHashBlake2b,
    string FramesMerkleHashBlake2b,
    int FrameCount,
    string VoiceReceiptHashBlake2b,
    string MusicCompositionReceiptHashBlake2b,
    string ReceiptHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.tier.c.real.shot.receipt.v1";
}
