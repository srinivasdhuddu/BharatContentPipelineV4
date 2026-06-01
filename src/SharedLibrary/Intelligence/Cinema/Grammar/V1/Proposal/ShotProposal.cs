// Bharat Cinema OS · E18.G5 — Shot proposal v1.

namespace SharedLibrary.Intelligence.Cinema.Grammar.V1.Proposal;

public sealed record ShotProposal(
    string Schema,
    string BookHashBlake2b,
    string RuleId,
    string BeatTag,
    string RecommendedFramingTag,
    string RecommendedMovementTag,
    long WeightMicro,
    string CounterfactualReason,
    bool NeverGatesDeterminism,
    string ProposalHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.cinema.grammar.proposal.v1";
}
