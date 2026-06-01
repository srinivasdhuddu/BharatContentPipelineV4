// Bharat Cinema OS · Universal Movie V3 Composition record.
// Heart-binding: wraps a verified V2 full-pillar fold + the source
// CinemaOsRequest + the deterministic UpcCompiledPerformancePlan.

using System.Collections.Generic;

namespace SharedLibrary.Intelligence.Movie.V3;

public sealed record MovieCompositionV3(
    string                Schema,
    string                MovieId,
    string                V2CompositionHashHex,
    string                SourceRequestHashHex,
    string                UpcCompileHashHex,
    string                UpcReasonTraceHashHex,
    string                UpcCounterfactualHashHex,
    IReadOnlyList<string> ReasonTrace,
    string                CompositionV3HashBlake2bHex,
    string                SignatureHex)
{
    public const string SchemaTag           = "cinema.movie.composition.v3";
    public const int    MinReasonTraceCount = 5;
    public const int    HashHexBytes        = 64;
}
