// Bharat Cinema OS · E18.G1 — Shot primitive.

namespace SharedLibrary.Intelligence.Cinema.Grammar.V1.Shot;

public sealed record ShotPrimitive(
    string Schema,
    string ShotId,
    string FramingTag,
    long LensMmMicro,
    string MovementTag,
    long DurationMicro,
    string ShotHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.cinema.grammar.shot.v1";
}
