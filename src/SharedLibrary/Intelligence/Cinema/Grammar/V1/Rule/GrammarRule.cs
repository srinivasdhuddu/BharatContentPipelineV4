// Bharat Cinema OS · E18.G2 — Grammar rule primitive.

namespace SharedLibrary.Intelligence.Cinema.Grammar.V1.Rule;

public sealed record GrammarRule(
    string Schema,
    string RuleId,
    string BeatTag,
    string RecommendedFramingTag,
    string RecommendedMovementTag,
    long WeightMicro,
    string RuleHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.cinema.grammar.rule.v1";
}
