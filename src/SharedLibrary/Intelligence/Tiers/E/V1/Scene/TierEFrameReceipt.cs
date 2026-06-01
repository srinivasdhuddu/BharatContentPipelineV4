// Bharat Cinema OS · E5.H1 — Tier-E frame receipt v1.

namespace SharedLibrary.Intelligence.Tiers.E.V1.Scene;

public sealed record TierEFrameReceipt(
    string Schema,
    string RequestHashBlake2b,
    int FrameIndex,
    string FrameBytesHashBlake2b,
    int WidthPx,
    int HeightPx,
    string MimeType,
    string RendererTag,
    string ReceiptHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.tier.e.real.frame.receipt.v1";
}
