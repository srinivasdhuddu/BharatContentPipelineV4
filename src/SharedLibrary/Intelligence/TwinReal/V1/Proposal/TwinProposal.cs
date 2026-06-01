// Bharat Cinema OS · E9.T5 — Twin proposal record.

namespace SharedLibrary.Intelligence.TwinReal.V1.Proposal;

public sealed record TwinProposal(
    string Schema,
    string PredictionHashBlake2b,
    long ScoreMicro,
    bool NeverGatesDeterminism,
    string Counterfactual,
    string ProposalHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.twin.real.proposal.v1";
}
