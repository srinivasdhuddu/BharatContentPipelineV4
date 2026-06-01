// Bharat Cinema OS · E15.T2 — Taste score input v1.

using System.Collections.Immutable;

namespace SharedLibrary.Intelligence.Taste.V1.Input;

public sealed record TasteScoreInput(
    string Schema,
    string ReceiptId,
    ImmutableArray<AxisScore> AxisScores,
    string InputHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.taste.input.v1";
}
