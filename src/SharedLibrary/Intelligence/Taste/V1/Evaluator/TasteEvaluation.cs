// Bharat Cinema OS · E15.T3 — Taste evaluation v1.

namespace SharedLibrary.Intelligence.Taste.V1.Evaluator;

public sealed record TasteEvaluation(
    string Schema,
    string WeightsHashBlake2b,
    string InputHashBlake2b,
    long RewardMicro,
    string CounterfactualReason,
    string EvaluationHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.taste.evaluation.v1";
}
