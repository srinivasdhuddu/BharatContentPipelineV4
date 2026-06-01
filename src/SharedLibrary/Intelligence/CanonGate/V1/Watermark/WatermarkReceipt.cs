// Bharat Cinema OS · E20.G3 — Canon watermark primitive.

namespace SharedLibrary.Intelligence.CanonGate.V1.Watermark;

public sealed record WatermarkReceipt(
    string Schema,
    string OutputHashBlake2b,
    string JobId,
    long Seed,
    string WatermarkHashBlake2b,
    string ReceiptHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.gate.canon.watermark.v1";
}
