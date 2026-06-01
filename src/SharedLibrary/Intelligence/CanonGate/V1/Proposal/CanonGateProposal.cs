// Bharat Cinema OS · E20.G5 — Canon gate proposal.

namespace SharedLibrary.Intelligence.CanonGate.V1.Proposal;

public sealed record CanonGateProposal(
    string Schema,
    string ReceiptHashBlake2b,
    bool Passed,
    string ViolationsConcatenated,
    string CounterfactualReason,
    bool NeverGatesDeterminism,
    string ProposalHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.gate.canon.proposal.v1";
}
