// Bharat Cinema OS · E19.K3 — Casting pool aggregate.

using System.Collections.Immutable;
using SharedLibrary.Intelligence.Cast.V1.Candidate;

namespace SharedLibrary.Intelligence.Cast.V1.Pool;

public sealed record CastingPool(
    string Schema,
    ImmutableArray<CastingCandidate> Candidates,
    string PoolHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.cast.pool.v1";
}
