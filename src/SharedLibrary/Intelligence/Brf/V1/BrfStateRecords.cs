// Bharat Cinema OS · Tier 5.3 · BRF Phase 27 — BRF Core Substance
// (BE-18). Signed 9-layer field-substance. Replaces "scene = location"
// with "scene = BRF state with reason-traced grammar layers".
//
// Nine bounded closed-form layers (NO learned weights, NO LLM):
//   1. EmotionalBias        — RasaVector reused (Tier 3.2 EmotionField)
//   2. TemporalBias         — enum {Slow, Normal, Fractured, Accelerated, Suspended}
//   3. SymbolicDensity      — double ∈ [0,1]
//   4. CameraGrammar        — enum {Handheld, Stillness, WideReverence, RapidCut, ImpossiblePov}
//   5. AcousticPhysics      — sealed quadruple (reverbMs, silenceDensity, lowFreqHz, compressionRatio)
//   6. NarrativePressure    — enum {Conflict, Reflection, Revelation, Pursuit, Repose}
//   7. MythicPotential      — double ∈ [0,1]
//   8. ConsciousnessBehavior — enum {Introspective, Outward, Chaotic, Dissolving, Coherent}
//   9. DestinyWeight        — double ∈ [0,1]
//
// Plus: AnchorRef (LokaAnchorId), Seed, KernelTraceId, ReasonTrace,
// CanonicalHashBlake2b, Signature. Charter RSA D=2753 E=17 N=3233.

namespace SharedLibrary.Intelligence.Brf.V1;

public enum TemporalBias
{
    Slow         = 1,
    Normal       = 2,
    Fractured    = 3,
    Accelerated  = 4,
    Suspended    = 5,
}

public enum CameraGrammar
{
    Handheld       = 1,
    Stillness      = 2,
    WideReverence  = 3,
    RapidCut       = 4,
    ImpossiblePov  = 5,
}

public enum NarrativePressure
{
    Conflict    = 1,
    Reflection  = 2,
    Revelation  = 3,
    Pursuit     = 4,
    Repose      = 5,
}

public enum ConsciousnessBehavior
{
    Introspective = 1,
    Outward       = 2,
    Chaotic       = 3,
    Dissolving    = 4,
    Coherent      = 5,
}

public sealed record AcousticPhysics(
    double ReverbMs,
    double SilenceDensity,    // [0,1]
    double LowFreqHz,
    double CompressionRatio)
{
    public const double ReverbMin           = 0.0;
    public const double ReverbMax           = 8000.0;
    public const double SilenceMin          = 0.0;
    public const double SilenceMax          = 1.0;
    public const double LowFreqMin          = 0.0;
    public const double LowFreqMax          = 250.0;
    public const double CompressionMin      = 1.0;
    public const double CompressionMax      = 32.0;
}

/// <summary>
/// One signed BRF state — the unified field at a single beat / frame.
/// Same anchor + same emotion-snapshot + same scene-event = byte-identical
/// BrfState across runs (deterministic replay). Counterfactual swaps
/// (e.g. emotional snapshot change) MUST shift at least 4 of 9 layers
/// — proven in lock gate.
/// </summary>
public sealed record BrfState(
    string                                                       Schema,
    LokaAnchorId                                                 AnchorRef,
    long                                                         Seed,
    string                                                       KernelTraceId,

    // --- 9 layers ---
    SharedLibrary.Intelligence.Ecpe.V1.EmotionField              EmotionalBias,        // L1
    TemporalBias                                                 TemporalBias,         // L2
    double                                                       SymbolicDensity,      // L3
    CameraGrammar                                                CameraGrammar,        // L4
    AcousticPhysics                                              AcousticPhysics,      // L5
    NarrativePressure                                            NarrativePressure,    // L6
    double                                                       MythicPotential,      // L7
    ConsciousnessBehavior                                        ConsciousnessBehavior,// L8
    double                                                       DestinyWeight,        // L9

    System.Collections.Generic.IReadOnlyList<string>             ReasonTrace,
    string                                                       CanonicalHashBlake2bHex,
    string                                                       SignatureHex)
{
    public const string SchemaTag           = "cinema.world.brf.state.v1";
    public const int    LayerCount          = 9;
    public const double UnitMin             = 0.0;
    public const double UnitMax             = 1.0;
    public const int    MinReasonTraceCount = 3;
}
