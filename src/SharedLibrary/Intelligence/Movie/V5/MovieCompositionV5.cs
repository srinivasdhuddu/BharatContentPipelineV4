// Bharat Cinema OS · Tier 8.4 · Movie V5 — V4 + per-beat ACPBR triple
// (audience-consciousness + physics-beyond-realism arrays bound across the
// full beat-arc). Additive: Movie/V1..V4/ untouched. Carries the dominant
// channel arc inline so downstream regen-loop / renderer can consume without
// recomputing.

using System.Collections.Generic;

namespace SharedLibrary.Intelligence.Movie.V5;

public sealed record MovieCompositionV5(
    string                Schema,
    string                MovieId,
    string                V4CompositionHashHex,
    string                SourceV1MovieHashHex,
    long                  BeatCount,
    IReadOnlyList<string> AcpbrConsciousnessHashes, // length = BeatCount
    IReadOnlyList<string> AcpbrPhysicsHashes,       // length = BeatCount
    IReadOnlyList<string> DominantChannelArc,       // length = BeatCount
    IReadOnlyList<string> ReasonTrace,
    string                CompositionV5HashBlake2bHex,
    string                SignatureHex)
{
    public const string SchemaTag           = "cinema.movie.composition.v5";
    public const int    MinReasonTraceCount = 5;
    public const int    HashHexBytes        = 64;
}
