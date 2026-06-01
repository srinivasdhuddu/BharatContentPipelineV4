// Bharat Cinema OS · E8.R4 — Regen decision receipt.

namespace SharedLibrary.Intelligence.Regen.V1.Decide;

public sealed record RegenDecisionReceipt(
    string Schema,
    string PolicyHashBlake2b,
    string ChainHashBlake2b,
    bool Allowed,
    string ReasonCode,
    string ReceiptHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.reflect.regen.receipt.v1";

    public const string ReasonAllowed = "allowed";
    public const string ReasonDeniedAttemptsExhausted = "denied-attempts-exhausted";
    public const string ReasonDeniedScoreMet = "denied-score-met";
}
