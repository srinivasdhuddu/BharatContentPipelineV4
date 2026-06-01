// Bharat Cinema OS · E20.G1 — Canon rule primitive.

namespace SharedLibrary.Intelligence.CanonGate.V1.Rule;

public sealed record CanonRule(
    string Schema,
    string RuleId,
    string Subject,
    string Predicate,
    string Object,
    string Severity,
    string RuleHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.gate.canon.rule.v1";
    public const string PredicateMustBe = "must-be";
    public const string PredicateMustNotBe = "must-not-be";
    public const string SeverityHard = "hard";
    public const string SeveritySoft = "soft";
}
