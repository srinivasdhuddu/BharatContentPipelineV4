// Bharat Cinema OS · E50 — Trio: ACS + Discovery + CPBR.
//   ACS  : deterministic audience-mind resonance per beat (CIL).
//   Disc : cinematic-discovery novelty (novel grammar combinations).
//   CPBR : cinematic physics beyond realism (emotion-bent physics
//          as signed reproducible per-beat parameter set).

namespace SharedLibrary.Intelligence.E50.V1;

public sealed record AcsResonanceScore(
    string Schema,
    int BeatIndex,
    int ResonanceScoreThousandths,
    string MoodTensorHashBlake2b,
    string AcsHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.acs.resonance.v1";
}

public sealed record DiscoveryNovelty(
    string Schema,
    string NoveltyTag,
    string GrammarCombinationHashBlake2b,
    int RarityScoreThousandths,
    string DiscoveryHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.disc.novelty.v1";
}

public enum CpbrEmotionAxis { Sadness, Hope, Fear }
public enum CpbrBendKind { Gravity, Wind, Depth }

public sealed record CpbrPhysicsBend(
    string Schema,
    int BeatIndex,
    CpbrEmotionAxis Emotion,
    CpbrBendKind Bend,
    int BendMagnitudeThousandths,
    string PhysicsHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.cpbr.physics.v1";
}

public sealed record E50TrioAttestation(
    string Schema,
    int BeatIndex,
    AcsResonanceScore Acs,
    DiscoveryNovelty Disc,
    CpbrPhysicsBend Cpbr,
    string TrioMerkleHashBlake2b,
    string AttestationHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.e50.trio.v1";
}
