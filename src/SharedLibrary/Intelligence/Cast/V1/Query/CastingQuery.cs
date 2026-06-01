// Bharat Cinema OS · E19.K2 — Casting query primitive.

namespace SharedLibrary.Intelligence.Cast.V1.Query;

public sealed record CastingQuery(
    string Schema,
    string QueryId,
    string RequiredMorphologyTag,
    string RequiredVoiceTag,
    string RequiredTemperamentTag,
    string QueryHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.cast.query.v1";
}
