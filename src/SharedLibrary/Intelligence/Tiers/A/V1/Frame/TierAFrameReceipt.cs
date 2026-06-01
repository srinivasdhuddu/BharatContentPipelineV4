// Bharat Cinema OS Â· E1.T1 â€” Tier A frame receipt (signed).
//
// Schema v1 capturing a single produced Tier A frame. Binds the
// signed request hash to the rendered bytes hash so the cache (T2)
// and producer (T3) cannot fabricate frames.

namespace SharedLibrary.Intelligence.Tiers.A.V1.Frame;

public sealed record TierAFrameReceipt(
    string Schema,
    string RequestHashBlake2b,
    string FrameBytesHashBlake2b,
    int WidthPx,
    int HeightPx,
    string MimeType,
    string ModelTag,
    string ReceiptHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.tier.a.real.frame.receipt.v1";
}
