// Bharat Cinema OS · Tier 7.5 · PLE E40 grammar audit packet (V1).
// Signed receipt asserting that a deterministic grammar-rule set was
// evaluated for a given NativityLane. Per-lane RuleCatalog is locked
// in code (Stage-1 minimal but real — every lane gets the same shape:
// SVO order assertion, noun-gender count, verb-tense count, sandhi
// joiner count). Rule values come from PleGrammarRuleCanon below.

using System.Collections.Generic;
using SharedLibrary.Intelligence.Cinema.V1;

namespace SharedLibrary.Intelligence.Ple.V1;

public sealed record PleGrammarRule(
    string  RuleId,           // canonical, e.g. "word-order"
    int     RuleOrdinal,      // dial position 1..N
    string  Assertion,        // canonical, e.g. "SOV" / "SVO"
    int     EvidenceCount);   // non-negative

public sealed record PleGrammarAuditPacket(
    string                       Schema,
    NativityLane                 Lane,
    int                          LaneOrdinal,
    string                       LaneTag,
    int                          RuleCount,
    IReadOnlyList<PleGrammarRule> Rules,
    string                       PacketHashBlake2bHex,
    string                       SignatureHex)
{
    public const string SchemaTag    = "cinema.ple.grammar.audit.v1";
    public const int    HashHexBytes = 64;
    public const int    MinRuleCount = 4;
}
