// Bharat Cinema OS · Tier 6.E38 · EmergentScoreEngine.
//
// === BGM SUBSTITUTION DEBT RETIREMENT (brother's E38 correction) ===
//
// Existing src/BgmService/Services/{PixabayMusicService, LocalMusicLibraryService}.cs
// are STOCK-LIBRARY LOOKUP — opposite of E38 "BGM emerging from world emotional state".
// They remain untouched (Law 15 additive).
//
// This substrate is the emergent path: BRF / ENS rasa snapshot \u2192
// signed EmotionalScoreDirective binding (raga, tala, instrument, envelope)
// that downstream symbolic synth (DDSP / raga-tala engine) + timbre layer
// (MusicGen / AudioCraft) consume. Sarvam = voice stays untouched.
//
// Pure-static, deterministic, no LLM, no IO.

namespace SharedLibrary.Intelligence.EmergentScore.V1;

/// <summary>
/// Canonical raga set. Each raga is rasa-aligned per classical theory:
/// Bhairavi  \u2192 Karuna   (compassion / pathos)
/// Yaman     \u2192 Shringara(romance / serenity)
/// Bhairav   \u2192 Bhaya    (devotional dread / awe)
/// Marwa     \u2192 Adbhuta  (wonder)
/// Hindola   \u2192 Hasya    (playful joy)
/// Darbari   \u2192 Vira     (heroic / grandeur)
/// Bilawal   \u2192 Shanta   (peace)
/// Asavari   \u2192 Bibhatsa (disgust / dissolution)
/// Malkauns  \u2192 Rudra    (wrath / fierce)
/// </summary>
public enum RagaId
{
    Bhairavi = 1,
    Yaman    = 2,
    Bhairav  = 3,
    Marwa    = 4,
    Hindola  = 5,
    Darbari  = 6,
    Bilawal  = 7,
    Asavari  = 8,
    Malkauns = 9,
}

/// <summary>Locked tala (rhythmic cycle) set, ordered by beat count.</summary>
public enum TalaId
{
    Adi      = 1,   // 8 beats — neutral baseline
    Rupaka   = 2,   // 7
    Dadra    = 3,   // 6  — light, romantic
    Tintal   = 4,   // 16 — slow grandeur
    Jhaptal  = 5,   // 10
    Chautal  = 6,   // 12 — heroic
    Ektal    = 7,   // 12 — devotional drut
    Keherwa  = 8,   // 8 — folk
}

/// <summary>Locked instrument families allowed for emergent score.</summary>
public enum ScoreInstrumentId
{
    Sitar     = 1,
    Veena     = 2,
    Bansuri   = 3,
    Sarangi   = 4,
    Tanpura   = 5,
    Tabla     = 6,
    Mridangam = 7,
    Pakhawaj  = 8,
}

public sealed record ScoreEnvelope(
    int    AttackMs,           // 0..5000
    int    SustainMs,          // 0..60000
    int    ReleaseMs,          // 0..10000
    double DynamicRange,       // 0..1, 0 = flat, 1 = full piano-to-forte
    int    TempoBpm)           // 30..240
{
    public const int    AttackMin = 0,    AttackMax    = 5_000;
    public const int    SustainMin = 0,   SustainMax   = 60_000;
    public const int    ReleaseMin = 0,   ReleaseMax   = 10_000;
    public const double DrMin = 0.0,      DrMax        = 1.0;
    public const int    TempoMin = 30,    TempoMax     = 240;
}

public sealed record EmotionalScoreDirective(
    string                                                                  Schema,
    string                                                                  BeatId,
    SharedLibrary.Intelligence.Brf.V1.LokaAnchorId                          AnchorRef,
    SharedLibrary.Intelligence.GenrePolicy.V1.GenreId                       Genre,

    // Dominant rasa derived from the snapshot \u2192 raga mapping
    SharedLibrary.Intelligence.Ecpe.V1.EmotionFieldId                       DominantRasa,
    RagaId                                                                  Raga,
    TalaId                                                                  Tala,
    ScoreInstrumentId                                                       LeadInstrument,
    ScoreEnvelope                                                           Envelope,

    System.Collections.Generic.IReadOnlyList<string>                        ReasonTrace,
    string                                                                  DirectiveHashBlake2bHex,
    string                                                                  SignatureHex)
{
    public const string SchemaTag           = "cinema.score.emergent.directive.v1";
    public const int    MinReasonTraceCount = 4;     // raga + tala + instrument + envelope
    public const int    HashHexBytes        = 64;
}
