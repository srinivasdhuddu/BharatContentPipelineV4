// Bharat Cinema OS · E19.K1 — Casting candidate primitive.

namespace SharedLibrary.Intelligence.Cast.V1.Candidate;

public sealed record CastingCandidate(
    string Schema,
    string CandidateId,
    string MorphologyTag,
    string VoiceTag,
    string TemperamentTag,
    long AvailabilityMicro,
    string CandidateHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.cast.candidate.v1";
}
