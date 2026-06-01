// Bharat Cinema OS · Tier 4.9 · NoIllusionAuditor (8-attestation).
//
// Charter: every claimed acting-verb MUST surface a signed attestation
// that the verb actually rendered. v1 enforces 8 canonical attestations
// (act, walk, speak, breathe, react, inhabit, obey-gravity,
// obey-determinism). Fail-closed: a single missing attestation refuses
// the bundle.
//
// Builds on Tier 4.5 CharacterKit (acting-verb permissions) and
// Tier 4.7 Lipsync (speak attestation).
//
// Charter Ns:
//   cinema.attest.noillusion.attestation
//   cinema.attest.noillusion.auditor

namespace SharedLibrary.Intelligence.NoIllusionAuditor.V1;

public enum NoIllusionAttestationId
{
    Act              = 1,
    Walk             = 2,
    Speak            = 3,
    Breathe          = 4,
    React            = 5,
    Inhabit          = 6,
    ObeyGravity      = 7,
    ObeyDeterminism  = 8,
}

public sealed record NoIllusionAttestation(
    string                  Schema,
    string                  CharacterId,
    long                    BeatIndex,
    NoIllusionAttestationId AttestationId,
    int                     AttestationOrdinal,
    bool                    Satisfied,
    string                  ProofReason,
    string                  EvidenceHashBlake2bHex,
    string                  ContentIdBlake2bHex,
    string                  AttestationHashBlake2bHex,
    string                  SignatureHex)
{
    public const string SchemaTag    = "cinema.attest.noillusion.attestation.v1";
    public const int    HashHexBytes = 64;
}

public sealed record NoIllusionAuditBundle(
    string                                                Schema,
    string                                                CharacterId,
    long                                                  BeatIndex,
    System.Collections.Generic.IReadOnlyList<NoIllusionAttestation> Attestations,
    bool                                                  AllSatisfied,
    string                                                BundleHashBlake2bHex,
    string                                                SignatureHex)
{
    public const string SchemaTag            = "cinema.attest.noillusion.bundle.v1";
    public const int    RequiredAttestations = 8;
}
