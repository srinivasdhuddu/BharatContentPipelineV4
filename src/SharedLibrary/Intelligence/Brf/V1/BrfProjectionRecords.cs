// Bharat Cinema OS · Tier 5.4 · BRF Phase 28 — Triple Projection (BE-19).
//
// One BrfState projects into three runtime channels via three
// deterministic, closed-form projection variants. ZERO re-render cost.
// AudienceBody channel directly enables Sreeni's "beauty and attraction".
//
// Charter:
//   - Records sealed, primary-ctor only.
//   - Three projections from the SAME BrfState MUST be pairwise distinct
//     on \u2265 4 of 9 layers (lock-gate fact).
//   - Antaranga unification: CharacterMirror saturated form (resonance
//     state \u2192 max) collapses the 9 layers to a consistent "inner-form"
//     reading of the same BrfState (proved by hash equality across a
//     family of saturated states).

namespace SharedLibrary.Intelligence.Brf.V1;

public enum BrfProjectionKind
{
    CharacterMirror   = 1,  // M_mirror(soul_id, resonance_state_hash)
    AntagonistPressure = 2, // M_pressure(antagonist_soul_id)
    AudienceBody      = 3,  // M_audience(audienceDial, culturalLane, livedState)
}

public sealed record BrfProjectionMatrix(
    string             Schema,
    BrfProjectionKind  Kind,
    int                Ordinal,
    string             ParameterFingerprintBlake2bHex,
    string             SignatureHex)
{
    public const string SchemaTag    = "cinema.world.brf.projection.matrix.v1";
    public const int    HashHexBytes = 64;
}

/// <summary>
/// The state-after-projection. Same 9 layers; values potentially shifted
/// by the projection. Carries provenance pointer back to the source
/// BrfState hash for replay/audit.
/// </summary>
public sealed record BrfProjection(
    string                                                       Schema,
    BrfProjectionKind                                            Kind,
    string                                                       SourceBrfStateHashBlake2bHex,
    string                                                       ProjectionMatrixHashBlake2bHex,

    SharedLibrary.Intelligence.Ecpe.V1.EmotionField              EmotionalBias,
    TemporalBias                                                 TemporalBias,
    double                                                       SymbolicDensity,
    CameraGrammar                                                CameraGrammar,
    AcousticPhysics                                              AcousticPhysics,
    NarrativePressure                                            NarrativePressure,
    double                                                       MythicPotential,
    ConsciousnessBehavior                                        ConsciousnessBehavior,
    double                                                       DestinyWeight,

    System.Collections.Generic.IReadOnlyList<string>             ReasonTrace,
    string                                                       CanonicalHashBlake2bHex,
    string                                                       SignatureHex)
{
    public const string SchemaTag           = "cinema.world.brf.projection.v1";
    public const int    LayerCount          = 9;
    public const int    MinReasonTraceCount = 3;
}
