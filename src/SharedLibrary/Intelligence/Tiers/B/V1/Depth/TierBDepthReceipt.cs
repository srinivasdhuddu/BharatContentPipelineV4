// Bharat Cinema OS Â· E2.B1 â€” Tier B depth receipt v1.
//
// Hashes the raw depth-map bytes (uint16 little-endian, one
// channel, WidthPx*HeightPx*2 bytes total in honest scope).

namespace SharedLibrary.Intelligence.Tiers.B.V1.Depth;

public sealed record TierBDepthReceipt(
    string Schema,
    string RequestHashBlake2b,
    string DepthMapBytesHashBlake2b,
    int WidthPx,
    int HeightPx,
    string MimeType,
    string ModelTag,
    string ReceiptHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.tier.b.real.depth.receipt.v1";
}
