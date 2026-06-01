// Bharat Cinema OS Â· E1.T5 â€” Tier A shot receipt v1.
//
// Composes signed frame receipts + signed voice receipt + signed
// E7 music composition receipt into a single shot-level signed
// receipt. The reseal capstone (T6) verifies the full chain
// against fixture inputs.

namespace SharedLibrary.Intelligence.Tiers.A.V1.Shot;

public sealed record TierAShotReceipt(
    string Schema,
    string ShotId,
    string FrameReceiptsAggregateHashBlake2b,
    string VoiceReceiptHashBlake2b,
    string MusicCompositionReceiptHashBlake2b,
    int FrameCount,
    string ReceiptHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.tier.a.real.shot.receipt.v1";
}
