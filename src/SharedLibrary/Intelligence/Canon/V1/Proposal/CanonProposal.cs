// Bharat Cinema OS · E17.C5 — Canon proposal v1.

namespace SharedLibrary.Intelligence.Canon.V1.Proposal;

public sealed record CanonProposal(
    string Schema,
    string CorpusHashBlake2b,
    string EntryId,
    long AffinityMicro,
    string CounterfactualReason,
    bool NeverGatesDeterminism,
    string ProposalHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.canon.proposal.v1";
}
