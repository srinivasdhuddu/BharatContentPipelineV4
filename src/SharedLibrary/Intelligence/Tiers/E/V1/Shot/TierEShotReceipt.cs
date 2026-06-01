// Bharat Cinema OS · E5.H5 — Tier-E shot receipt v1.

namespace SharedLibrary.Intelligence.Tiers.E.V1.Shot;

public sealed record TierEShotReceipt(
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
    public const string SchemaTag = "cinema.tier.e.real.shot.receipt.v1";
}
