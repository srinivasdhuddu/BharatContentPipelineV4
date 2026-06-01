// Bharat Cinema OS · E24 — Replay Theatre.
// Any past receipt re-renders byte-equivalent output;
// differential gate Blake2b ==.

namespace SharedLibrary.Intelligence.Replay.V1;

public sealed record ReplayRequestReceipt(
    string Schema,
    string JobId,
    string OriginalReceiptHashBlake2b,
    string OriginalOutputHashBlake2b,
    long RequestedAtMicros,
    string RequestHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.replay.request.v1";
}

public enum ReplayVerdict
{
    Pass = 0,
    Fail = 1,
}

public sealed record ReplayResultReceipt(
    string Schema,
    string JobId,
    string RequestHashBlake2b,
    string OriginalOutputHashBlake2b,
    string ReproducedOutputHashBlake2b,
    bool ByteEquivalent,
    ReplayVerdict Verdict,
    string ResultHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.replay.result.v1";
}
