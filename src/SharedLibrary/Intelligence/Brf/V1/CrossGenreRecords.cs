// Bharat Cinema OS · BRF Cross-Genre records (universal — any movie).
//
// Five enforced invariants on an assembled movie:
//   1. Archetype Hard-Ceiling Σ ≤ 24
//   2. Cross-Genre Reuse ≥ 60%
//   3. Beauty average ≥ 0.65
//   4. Liminal mode coverage: every genre hits ≥1 Liminal AND ≥1 Archetypal
//   5. Resonance Density ≥ 0.5

namespace SharedLibrary.Intelligence.Brf.V1;

public sealed record MovieFrame(
    string                                                                    FrameId,
    LokaAnchorId                                                              Anchor,
    SharedLibrary.Intelligence.GenrePolicy.V1.GenreId                         Genre,
    TerrainArchetypeId                                                        Archetype,
    BeautyFrame                                                               Beauty,
    BrfActivation                                                             Activation);

public sealed record CrossGenreVerdict(
    string                                                                    Schema,
    string                                                                    MovieId,
    int                                                                       FrameCount,
    int                                                                       DistinctArchetypeCount,
    double                                                                    CrossGenreReuseRatio,
    double                                                                    AverageBeauty,
    int                                                                       DistinctLokaCount,
    int                                                                       ResonanceLinkCount,
    double                                                                    ResonanceDensity,
    bool                                                                      ArchetypeCeilingOk,
    bool                                                                      CrossGenreReuseOk,
    bool                                                                      BeautyAverageOk,
    bool                                                                      LiminalCoverageOk,
    bool                                                                      ResonanceDensityOk,
    bool                                                                      AllFiveOk,
    System.Collections.Generic.IReadOnlyList<string>                          ReasonTrace,
    string                                                                    VerdictHashBlake2bHex,
    string                                                                    SignatureHex)
{
    public const string SchemaTag                  = "cinema.world.brf.crossgenre.verdict.v1";
    public const int    ArchetypeHardCeiling       = 24;
    public const double CrossGenreReuseTarget      = 0.60;
    public const double BeautyAverageTarget        = 0.65;
    public const double ResonanceDensityTarget     = 0.50;
    public const int    MinReasonTraceCount        = 5;
    public const int    HashHexBytes               = 64;
}
