// Bharat Cinema OS · E49 — Cinematic Possibility Exploration (ERSE).
// Behind determinism, proposal-only: deterministic search over a
// small set of pacing / framing / silence / scoring variants per
// beat. Signed proposals; NeverGatesDeterminism MUST equal true.
// CIL #1..#5.

using System.Collections.Immutable;

namespace SharedLibrary.Intelligence.Erse.V1;

public enum ErseVariantAxis
{
    Pacing,
    Framing,
    Silence,
    Scoring,
}

public sealed record ErseProposal(
    string Schema,
    int BeatIndex,
    ErseVariantAxis Axis,
    string VariantTag,
    string SeedHashBlake2b,
    int ScoreThousandths,
    bool NeverGatesDeterminism,
    string ProposalHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.erse.proposal.v1";
}

public sealed record ErseProposalBundle(
    string Schema,
    string JobId,
    int BeatIndex,
    ImmutableArray<ErseProposal> Proposals,
    string ProposalsMerkleHashBlake2b,
    string BundleHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.erse.bundle.v1";
}
