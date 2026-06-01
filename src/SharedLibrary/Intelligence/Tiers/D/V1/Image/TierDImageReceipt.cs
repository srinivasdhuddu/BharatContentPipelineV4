// Bharat Cinema OS · E4.D1 — Tier-D image receipt (signed).

namespace SharedLibrary.Intelligence.Tiers.D.V1.Image;

public sealed record TierDImageReceipt(
    string Schema,
    string RequestHashBlake2b,
    string ImageBytesHashBlake2b,
    int WidthPx,
    int HeightPx,
    string MimeType,
    string ModelTag,
    string ReceiptHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.tier.d.real.image.receipt.v1";
    public const string MimePng = "image/png";
}
