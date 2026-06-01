// Bharat Cinema OS Â· E3.C1 â€” Tier C frame receipt v1.
//
// One receipt per rendered cinematic frame. Bytes are the
// canonical PNG output of the Blender EEVEE renderer (or a
// deterministic fixture stand-in in CI). MimeType pinned to
// "image/png" in honest scope.

namespace SharedLibrary.Intelligence.Tiers.C.V1.Scene;

public sealed record TierCFrameReceipt(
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
    public const string SchemaTag = "cinema.tier.c.real.frame.receipt.v1";
}
