// Bharat Cinema OS · E12 — Innovation Pillars 1..5.
// Router 5/5, hash-keyed reuse, short-circuit planner, cohort
// learner, op-zero — all proven on the 221-sample run.

using System.Collections.Immutable;

namespace SharedLibrary.Intelligence.InnovationPillars.V1;

public enum InnovationPillarKind
{
    RouterFiveOfFive,
    HashKeyedReuse,
    ShortCircuitPlanner,
    CohortLearner,
    OpZero,
}

public sealed record InnovationPillarProof(
    string Schema,
    InnovationPillarKind Pillar,
    int SamplesEvaluated,
    int SamplesPassed,
    string EvidenceBundleHashBlake2b,
    string PillarProofHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.innovation.pillar.v1";
}

public sealed record InnovationPillarsAttestation(
    string Schema,
    int TotalSamples,
    ImmutableArray<InnovationPillarProof> Pillars,
    string PillarsMerkleHashBlake2b,
    string AttestationHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.innovation.pillars.v1";
}
