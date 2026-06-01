// Bharat Cinema OS · E8.R3 — Regen chain aggregate.

using System.Collections.Immutable;
using SharedLibrary.Intelligence.Regen.V1.Request;

namespace SharedLibrary.Intelligence.Regen.V1.Chain;

public sealed record RegenChain(
    string Schema,
    string Axis,
    ImmutableArray<RegenRequest> Requests,
    string ChainHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.reflect.regen.chain.v1";
}
