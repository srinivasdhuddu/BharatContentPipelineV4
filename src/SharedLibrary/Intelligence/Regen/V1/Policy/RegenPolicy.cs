// Bharat Cinema OS · E8.R2 — Regen policy primitive.

namespace SharedLibrary.Intelligence.Regen.V1.Policy;

public sealed record RegenPolicy(
    string Schema,
    string PolicyId,
    int MaxAttempts,
    long ThresholdMicro,
    string PolicyHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.reflect.regen.policy.v1";
}
