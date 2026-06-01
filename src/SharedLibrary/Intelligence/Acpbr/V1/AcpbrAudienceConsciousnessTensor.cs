// Bharat Cinema OS · Tier 8.1 · ACPBR (E50) Audience Consciousness Tensor record.
// Per-beat audience-consciousness projection. 8 canonical channels in [0,1].
// Bound to a signed MovieComposition via SourceMovieHashHex.

using System.Collections.Generic;

namespace SharedLibrary.Intelligence.Acpbr.V1;

public sealed record AcpbrChannel(string Name, double Value);

public sealed record AcpbrAudienceConsciousnessTensor(
    string                       Schema,
    string                       MovieId,
    long                         BeatId,
    IReadOnlyList<AcpbrChannel>  Channels,
    string                       DominantChannelName,
    double                       DominantChannelValue,
    IReadOnlyList<string>        ReasonTrace,
    string                       SourceMovieHashHex,
    string                       TensorHashBlake2bHex,
    string                       SignatureHex)
{
    public const string SchemaTag           = "cinema.acpbr.consciousness.v1";
    public const int    ChannelCount        = 8;
    public const int    HashHexBytes        = 64;
    public const int    MinReasonTraceCount = 4;

    public static readonly IReadOnlyList<string> CanonicalChannelNames = new[]
    {
        "attention", "awe", "catharsis", "empathy",
        "fear",      "joy", "suspense",  "surrender",
    };
}
