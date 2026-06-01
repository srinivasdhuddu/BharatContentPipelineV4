// Bharat Cinema OS · E19.K5 — Casting proposal record.

namespace SharedLibrary.Intelligence.Cast.V1.Proposal;

public sealed record CastingProposal(
    string Schema,
    string PoolHashBlake2b,
    string QueryId,
    string CandidateId,
    long ScoreMicro,
    string CounterfactualReason,
    bool NeverGatesDeterminism,
    string ProposalHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.cast.proposal.v1";
}
