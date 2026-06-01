// Bharat Cinema OS · E8.R5 — Regen proposal.

namespace SharedLibrary.Intelligence.Regen.V1.Proposal;

public sealed record RegenProposal(
    string Schema,
    string ReceiptHashBlake2b,
    bool Allowed,
    string ReasonCode,
    int AttemptCount,
    string CounterfactualReason,
    bool NeverGatesDeterminism,
    string ProposalHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.reflect.regen.proposal.v1";
}
