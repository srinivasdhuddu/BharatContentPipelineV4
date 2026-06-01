// Bharat Master P0k — Pillar Reflect · ReflectiveVerdict records.
//
// Per CINEMA_OS_BROTHER_VISION_2026.md §4 P0k row + §1 layer 11:
// the system watches its own output, simulates an audience
// subconscious twin, scores along ReflectAxis, emits a
// counterfactual on every score, and binds a CognitiveBundleHash
// so the downstream ProvenanceClaim is anchored.
//
// Sealed records, primary-ctor only (Lock-Practice Charter rule #6).
// Equality is structural so canonical-JSON signing is stable across
// runs (charter rule #4 determinism contract).

using System.Collections.Immutable;
using CinemaOS.Ccg;
using CinemaOS.Field;

namespace CinemaOS.Reflect;

/// <summary>
/// One tick's reflective input — prior + current state plus CIL #2
/// cache-key components and CIL #4 privacy budget. The Pass is a
/// pure function of this record.
/// </summary>
public sealed record ReflectInput(
    DateTimeOffset TimestampUtc,
    EmotionalField PreviousField,
    EmotionalField CurrentField,
    CinematicGravityTensor PreviousTensor,
    CinematicGravityTensor CurrentTensor,
    string PreviousBeatKind,
    string CurrentBeatKind,
    ImmutableArray<string> PreviousSymbolTokens,
    ImmutableArray<string> CurrentSymbolTokens,
    string Seed,
    string ModelVersionWeightsHash,
    double PrivacyBudgetEpsilon);

/// <summary>
/// Audience Subconscious Twin projection — a frozen "ideal-viewer"
/// estimate derived from the current emotional field. NOT a model,
/// NOT a SaaS call — a defensible, pure algebraic projection.
/// Valence ∈ [-1, 1]; Arousal ∈ [0, 1]; PredictedResonance ∈ [0, 1].
/// </summary>
public sealed record AudienceTwinProjection(
    double Valence,
    double Arousal,
    double PredictedResonance,
    string Reason);

/// <summary>
/// One axis score plus its counterfactual (CIL #3). Score and
/// Counterfactual are <c>NaN</c> when the privacy budget is frozen
/// (CIL #4) — in that case <see cref="Reason"/> says so.
/// </summary>
public sealed record ReflectScore(
    ReflectAxis Axis,
    double Score,
    double Counterfactual,
    string Reason);

/// <summary>
/// The signed verdict. <see cref="CognitiveBundleHashHex"/> is the
/// CIL #5 bundle-hash that the downstream ProvenanceClaim embeds.
/// <see cref="CacheKeyHex"/> is the CIL #2 seed-replayable inference
/// cache key (Blake2b over seed || weightsHash || hash(canonical(input))).
/// </summary>
public sealed record ReflectiveVerdict(
    DateTimeOffset TimestampUtc,
    ImmutableArray<ReflectScore> Scores,
    AudienceTwinProjection AudienceTwin,
    double OverallResonance,
    bool PrivacyFrozen,
    string CacheKeyHex,
    string CognitiveBundleHashHex,
    string Reason);
