// Bharat Cinema OS · E9.T2 — Twin input primitive.

using System.Collections.Immutable;

namespace SharedLibrary.Intelligence.TwinReal.V1.Input;

public sealed record TwinInput(
    string Schema,
    string InputId,
    long SeedMicro,
    ImmutableArray<long> Features,
    string InputHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.twin.real.input.v1";
}
