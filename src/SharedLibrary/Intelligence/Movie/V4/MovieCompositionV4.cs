// Bharat Cinema OS · Tier 7.5 · Movie V4 — V3 + PLE grammar binding.
// Additive: Movie/V3/ untouched. Adds Movie/V4/.

using System.Collections.Generic;

namespace SharedLibrary.Intelligence.Movie.V4;

public sealed record MovieCompositionV4(
    string                Schema,
    string                MovieId,
    string                V3CompositionHashHex,
    string                GrammarPacketHashHex,
    string                LaneTag,
    int                   LaneOrdinal,
    IReadOnlyList<string> ReasonTrace,
    string                CompositionV4HashBlake2bHex,
    string                SignatureHex)
{
    public const string SchemaTag           = "cinema.movie.composition.v4";
    public const int    MinReasonTraceCount = 4;
    public const int    HashHexBytes        = 64;
}
