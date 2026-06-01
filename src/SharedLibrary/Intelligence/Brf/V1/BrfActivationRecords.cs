// Bharat Cinema OS · Tier 5.5 · BRF Phase 29 — Liminal Activation
// Threshold (BE-20).
//
// Spaces transition deliberately Ordinary \u2192 Liminal \u2192 Archetypal when
// emotional intensity crosses signed per-genre thresholds. "Most
// beauty is born here" (locked spec). Closed-form determinism, no LLM.
//
// Brother-signed per-genre thresholds (from the BRF lock plan):
//   Devotional 0.35, Mythology 0.40, Moral 0.50, Historical 0.55,
//   Biography 0.55, Educational 0.65, Romance 0.55, Comedy 0.75,
//   Thriller 0.60, Adventure 0.60, Fantasy 0.55, SciFi 0.65.

namespace SharedLibrary.Intelligence.Brf.V1;

public enum LiminalActivationMode
{
    Ordinary    = 1,
    Liminal     = 2,
    Archetypal  = 3,
}

public sealed record LiminalThresholdEntry(
    SharedLibrary.Intelligence.GenrePolicy.V1.GenreId Genre,
    int                                               GenreOrdinal,
    double                                            EnterLiminal,    // Ordinary \u2192 Liminal
    double                                            EnterArchetypal) // Liminal  \u2192 Archetypal
{
    public const double Min = 0.0;
    public const double Max = 1.0;
}

public sealed record LiminalThresholdTable(
    string                                                          Schema,
    System.Collections.Generic.IReadOnlyList<LiminalThresholdEntry> Entries,
    string                                                          TableHashBlake2bHex,
    string                                                          SignatureHex)
{
    public const string SchemaTag      = "cinema.world.brf.liminal.threshold.v1";
    public const int    GenreCardinality = 12;
}

public sealed record BrfActivation(
    string                                                       Schema,
    LokaAnchorId                                                 AnchorRef,
    SharedLibrary.Intelligence.GenrePolicy.V1.GenreId            Genre,
    int                                                          GenreOrdinal,
    double                                                       CurrentIntensity,    // [0,1]
    double                                                       LiminalThreshold,
    double                                                       ArchetypalThreshold,
    LiminalActivationMode                                        Mode,
    string                                                       OrdinaryGrammarHashBlake2bHex,
    string                                                       ArchetypalGrammarHashBlake2bHex,
    System.Collections.Generic.IReadOnlyList<string>             ReasonTrace,
    string                                                       CanonicalHashBlake2bHex,
    string                                                       SignatureHex)
{
    public const string SchemaTag           = "cinema.world.brf.activation.v1";
    public const int    MinReasonTraceCount = 3;
    public const int    HashHexBytes        = 64;
}
