// BCOS-D1 — Bharat Cinema OS Director, Phase 1.
// Pure data records for the journey-film SEQUENCE layer that lives ABOVE
// the existing per-shot ShotPlan/ShotEntry primitives. Adds the missing
// "Chennai S1 → Mahabalipuram S2 → ... → Rameswaram S6" organising unit
// that the original pilot collapsed against (single beat list, single talking head).
//
// Reason-trace namespace: VL.cog.dir.seq
//
// Charter contract:
//   * Sealed records, primary-constructor only. No body validators.
//   * Every field JsonPropertyName-tagged for stable canonical JSON.
//   * Determinism: a SequencePlan is byte-identical iff its inputs are.
//   * Deterministic hash via SequencePlanHasher (SHA-256, 64 hex chars).
//   * Substrate-only: this file imports nothing outside SharedLibrary.
// * Zero call into Half B (original-pilot quarantine).

using System.Text.Json.Serialization;

namespace SharedLibrary.Director;

/// <summary>
/// Ordered cultural-lane stack for one sequence — read most-specific first.
/// Example for Film #1 S2 Mahabalipuram: ["te-IN-classical","ta-IN-pallava","in-temple-stone-7c"].
/// The first lane wins for narrator voice; subsequent lanes inform iconography
/// + BGM + ornamentation. Storage as ordered list (NOT a set) is intentional:
/// rotation of the same lanes is a different plan.
/// </summary>
public sealed record CulturalLaneStack(
    [property: JsonPropertyName("lanes")] IReadOnlyList<string> Lanes
);

/// <summary>
/// Inner-monologue narrator beat that runs PARALLEL to per-shot dialogue.
/// One sequence carries at most one narrator beat (the philosophical line that
/// spans the location). Distinct from per-shot Dialogue inside ShotEntry.
/// CadenceKey selects the prosody contract used by D2 (TeluguBeatCanonicalizer).
/// </summary>
public sealed record SequenceNarratorBeat(
    [property: JsonPropertyName("languageTag")] string LanguageTag,        // BCP-47, e.g. "te-IN"
    [property: JsonPropertyName("cadenceKey")] string CadenceKey,          // "free" | "classical8" | "dwipada" | "utpalamala"
    [property: JsonPropertyName("targetLine")] string TargetLine,          // canonical poetry-prose target text
    [property: JsonPropertyName("targetDurationSec")] double TargetDurationSec
);

/// <summary>
/// Cinematic transition philosophy from this sequence to the next.
/// Distinct from per-shot CutStyle. Operates at sequence boundary.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum SequenceTransition
{
    HardBoundary = 0,         // chapter card / black
    MatchOnMotion = 1,        // last shot motion → first shot motion
    MatchOnSymbol = 2,        // shared icon (lamp, pillar, water) anchors cut
    DissolveTimePass = 3,     // long dissolve, time passes
    NarratorBridge = 4,       // narrator carries over the cut
    SilenceHold = 5           // beat of silence between sequences
}

/// <summary>
/// One Sequence — a journey-film organising unit. Holds an ordered, contiguous
/// slice of the master shot list (referenced by Index range, NOT copied) plus
/// sequence-level metadata. Keeping shots out of the sequence record means a
/// single ShotPlan is the source of truth and there is no shot-duplication risk.
/// </summary>
public sealed record SequenceEntry(
    [property: JsonPropertyName("index")] int Index,                         // 0-based ordinal in the journey
    [property: JsonPropertyName("sequenceId")] string SequenceId,            // e.g. "f1-tnarc-S1-chennai"
    [property: JsonPropertyName("locationId")] string LocationId,            // catalog id, e.g. "in-tn-chennai-marina"
    [property: JsonPropertyName("displayTitle")] string DisplayTitle,        // human-readable, e.g. "Arrival — Chennai"
    [property: JsonPropertyName("themeKey")] string ThemeKey,                // e.g. "arrival" | "encounter" | "revelation"
    [property: JsonPropertyName("culturalLanes")] CulturalLaneStack CulturalLanes,
    [property: JsonPropertyName("shotIndexFromInclusive")] int ShotIndexFromInclusive,
    [property: JsonPropertyName("shotIndexToExclusive")] int ShotIndexToExclusive,
    [property: JsonPropertyName("targetDurationSec")] double TargetDurationSec,
    [property: JsonPropertyName("narratorBeat")] SequenceNarratorBeat? NarratorBeat,
    [property: JsonPropertyName("transitionToNext")] SequenceTransition TransitionToNext,
    [property: JsonPropertyName("notes")] string? Notes
);

/// <summary>
/// Full journey direction. Carries the master ShotPlan (existing primitive) and
/// the new Sequence layer above it. <c>JourneyHash</c> is the SHA-256 of the
/// canonical SequencePlan body produced by <see cref="SequencePlanHasher"/> and
/// MUST match a freshly-recomputed value at any point in the pipeline.
/// </summary>
public sealed record SequencePlan(
    [property: JsonPropertyName("journeyId")] string JourneyId,              // e.g. "f1-tnarc-2026"
    [property: JsonPropertyName("shotPlan")] ShotPlan ShotPlan,
    [property: JsonPropertyName("sequences")] IReadOnlyList<SequenceEntry> Sequences,
    [property: JsonPropertyName("totalDurationSec")] double TotalDurationSec,
    [property: JsonPropertyName("journeyHash")] string JourneyHash
);
