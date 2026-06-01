// Bharat Cinema OS · E16.D5 — Story proposal v1.

using System.Collections.Immutable;

namespace SharedLibrary.Intelligence.StoryDiscover.V1.Proposal;

public sealed record StoryProposal(
    string Schema,
    string GraphHashBlake2b,
    ImmutableArray<string> PathNodeIds,
    long ScoreMicro,
    string CounterfactualReason,
    bool NeverGatesDeterminism,
    string ProposalHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.story.discover.proposal.v1";
}
