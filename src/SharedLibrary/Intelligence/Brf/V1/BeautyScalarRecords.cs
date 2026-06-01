// Bharat Cinema OS · Tier 5.6 · BRF Phase 30 — Beauty Scalar &
// Rasa-Sangam Engine (BE-21).
//
// === BROTHER'S HIGHEST-VALUE PRIMITIVE ===
// Beauty is NOT an opinion. It is a deterministic, signed, auditable
// geometric mean of FOUR independent harmonics:
//
//   H_v  Visual   (golden-ratio + triadic colour + negative-space)
//   H_a  Acoustic (silence-density \u00d7 music-rasa-alignment \u00d7 ambient-bed-phase)
//   H_t  Temporal (cut-cadence vs ENS tempo)
//   H_f  Field    (FieldAxis 8-channel alignment with intended emotional curve)
//
//   Beauty_frame = (H_v \u00b7 H_a \u00b7 H_t \u00b7 H_f) ^ (1/4)
//
// CRITICAL invariant: any harmonic = 0 \u2192 Beauty_frame = 0. You cannot
// fake completeness. Mute audio \u2192 Beauty = 0. Pure stillness in a
// scene that should pulse \u2192 H_t collapses \u2192 Beauty collapses.
//
// All values \u2208 [0, 1]. Determinism: same harmonics \u2192 byte-identical
// signed BeautyFrame across machines. NO randomness, NO LLM.
//
// Reason-trace contract: every signed BeautyFrame carries a structured
// reason-trace listing each harmonic and the floor it imposed (so any
// drop in Beauty can be audited to "which harmonic killed it?").

namespace SharedLibrary.Intelligence.Brf.V1;

public sealed record BeautyHarmonics(
    double HVisual,    // [0,1]
    double HAcoustic,  // [0,1]
    double HTemporal,  // [0,1]
    double HField)     // [0,1]
{
    public const double HMin = 0.0;
    public const double HMax = 1.0;
}

public sealed record BeautyFrame(
    string                                                       Schema,
    string                                                       FrameId,
    LokaAnchorId                                                 AnchorRef,
    SharedLibrary.Intelligence.GenrePolicy.V1.GenreId            Genre,
    int                                                          GenreOrdinal,

    BeautyHarmonics                                              Harmonics,
    double                                                       BeautyFrameScore,  // geometric mean

    System.Collections.Generic.IReadOnlyList<string>             ReasonTrace,
    string                                                       FrameHashBlake2bHex,
    string                                                       SignatureHex)
{
    public const string SchemaTag           = "cinema.world.brf.beauty.frame.v1";
    public const double BeautyMin           = 0.0;
    public const double BeautyMax           = 1.0;
    public const int    MinReasonTraceCount = 4;  // one per harmonic
    public const int    HashHexBytes        = 64;
}
