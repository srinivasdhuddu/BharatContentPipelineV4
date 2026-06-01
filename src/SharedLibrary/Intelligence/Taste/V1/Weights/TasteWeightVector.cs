// Bharat Cinema OS · E15.T1 — Taste weight vector v1.

using System.Collections.Immutable;

namespace SharedLibrary.Intelligence.Taste.V1.Weights;

public sealed record TasteWeightVector(
    string Schema,
    string WeightsVersion,
    ImmutableArray<TasteAxisWeight> Weights,
    string WeightsHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.taste.weights.v1";
}
