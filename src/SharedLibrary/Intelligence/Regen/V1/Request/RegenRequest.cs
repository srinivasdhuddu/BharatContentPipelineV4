// Bharat Cinema OS · E8.R1 — Regen request primitive.

namespace SharedLibrary.Intelligence.Regen.V1.Request;

public sealed record RegenRequest(
    string Schema,
    string RequestId,
    string Axis,
    string PreviousReceiptHashBlake2b,
    int AttemptCount,
    long ScoreMicro,
    long ThresholdMicro,
    string RequestHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.reflect.regen.request.v1";
    public const int MaxAttempts = 3;
}
