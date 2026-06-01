// Bharat Cinema OS · E13.T5 — Beat timeline receipt v1.

namespace SharedLibrary.Intelligence.Thermo.V1.Timeline;

public sealed record BeatTimelineReceipt(
    string Schema,
    string RunId,
    int FromStepIndex,
    int ToStepIndex,
    string BeatsMerkleHashBlake2b,
    int BeatCount,
    string ReceiptHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.thermo.timeline.receipt.v1";
}
