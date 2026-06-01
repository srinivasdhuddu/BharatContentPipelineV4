// Bharat Cinema OS · Tier 4.1 · Genre Policies substrate.
//
// 12 brother-signed genre policies. Each policy holds a rasa-bias
// distribution over the 9 Natyashastra rasas (reuses
// SharedLibrary.Intelligence.Ecpe.V1.EmotionFieldId) plus a
// ThetaLeaveCeiling parameter controlling BRF traversal kernel
// "leave-region" probability ceiling.
//
// Manifest invariant: exactly 12 policies, one per GenreId, strictly
// ascending GenreOrdinal, each policy's rasa biases L1-sum to 1.0
// within 1e-6.
//
// Pure-static evaluator. NO LLM. NO randomness. Deterministic.
//
// Charter Ns:
//   cinema.taxonomy.genre.policy / .manifest / .evaluator

namespace SharedLibrary.Intelligence.GenrePolicy.V1;

public enum GenreId
{
    Mythology     = 1,
    Devotional    = 2,
    RealistDrama  = 3,
    Comedy        = 4,
    Tragedy       = 5,
    Action        = 6,
    Romance       = 7,
    Suspense      = 8,
    SciFi         = 9,
    Historical    = 10,
    Documentary   = 11,
    Folktale      = 12,
}

public sealed record RasaBias(
    SharedLibrary.Intelligence.Ecpe.V1.EmotionFieldId Rasa,
    int    RasaOrdinal,
    double Weight)
{
    public const string SchemaTag = "cinema.taxonomy.genre.rasa-bias.v1";
    public const double WeightMin = 0.0;
    public const double WeightMax = 1.0;
}

public sealed record GenrePolicy(
    GenreId Genre,
    int     GenreOrdinal,
    System.Collections.Generic.IReadOnlyList<RasaBias> RasaBiases,
    double  ThetaLeaveCeiling)
{
    public const string SchemaTag         = "cinema.taxonomy.genre.policy.v1";
    public const double ThetaMin          = 0.0;
    public const double ThetaMax          = 1.0;
    public const double L1NormTolerance   = 1e-6;
}

public sealed record GenrePolicyManifest(
    string Schema,
    System.Collections.Generic.IReadOnlyList<GenrePolicy> Policies,
    string ContentIdBlake2b,
    string ManifestHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag    = "cinema.taxonomy.genre.manifest.v1";
    public const int    GenreCount   = 12;
}
