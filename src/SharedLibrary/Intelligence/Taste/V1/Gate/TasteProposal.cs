// Bharat Cinema OS · E15.T5 — Taste proposal v1.

namespace SharedLibrary.Intelligence.Taste.V1.Gate;

public sealed record TasteProposal(
    string Schema,
    string EvaluationHashBlake2b,
    string ProposalKind,
    long RewardMicro,
    bool NeverGatesDeterminism,
    string ProposalHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.taste.proposal.v1";
}
