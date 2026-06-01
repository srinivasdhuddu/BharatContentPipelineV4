// Bharat Cinema OS · E4.D5 — Tier-D shot receipt v1.

namespace SharedLibrary.Intelligence.Tiers.D.V1.Shot;

public sealed record TierDShotReceipt(
    string Schema,
    string ShotId,
    string PlacementReceiptHashBlake2b,
    string ImagesMerkleHashBlake2b,
    int ImageCount,
    string VoiceReceiptHashBlake2b,
    string MusicCompositionReceiptHashBlake2b,
    string ReceiptHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.tier.d.real.shot.receipt.v1";
}
