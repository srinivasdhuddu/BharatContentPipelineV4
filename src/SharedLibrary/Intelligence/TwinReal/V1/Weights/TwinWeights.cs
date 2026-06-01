// Bharat Cinema OS · E9.T1 — Twin weights primitive.

using System.Collections.Immutable;

namespace SharedLibrary.Intelligence.TwinReal.V1.Weights;

public sealed record TwinWeights(
    string Schema,
    string WeightsId,
    long VersionMicro,
    ImmutableArray<long> Weights,
    string WeightsHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.twin.real.weights.v1";
}
