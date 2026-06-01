// BCOS-D2 — Telugu narrator beat record + cadence enum + breath marks.
//
// The MISSING layer between the English script beat and the TTS adapter:
// an explicit Telugu poetry-prose target line with cadence contract and
// breath-mark positions. Without this layer the original pilot went directly from
// English beat → English-default TTS, skipping the Telugu inner-monologue
// track Bharat Cinema OS Film #1 is built on.
//
// Reason-trace namespace: VL.cog.dir.lang.te.poetry
//
// Charter contract:
//   * Sealed records, primary-ctor only. No body validators.
//   * Cadence + breath are first-class — not free-form strings.
//   * Determinism: byte-stable canonical form via TeluguBeatCanonicalizer.

using System.Text.Json.Serialization;

namespace SharedLibrary.Director;

/// <summary>
/// Prosody contract for a Telugu narrator beat. Selects the canonical line-shape
/// the downstream LLM bake (and the seed-cache key it produces) is conditioned on.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum TeluguCadence
{
    /// <summary>Modern free-verse / prose. No syllable count enforced.</summary>
    Free = 0,
    /// <summary>Classical 8-syllable per pada baseline (madhuram register).</summary>
    Classical8 = 1,
    /// <summary>Dwipada — paired-line couplet, Pothana lineage.</summary>
    Dwipada = 2,
    /// <summary>Utpalamala — 20-syllable champakam metre, ornate register.</summary>
    Utpalamala = 3
}

/// <summary>Length of pause inserted at this position in the line.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum BreathKind
{
    Short = 0,
    Medium = 1,
    Long = 2,
    PhraseEnd = 3
}

/// <summary>One breath mark anchored by a 0-based UTF-16 character offset
/// into the canonical NFC-normalised target line.</summary>
public sealed record BreathMark(
    [property: JsonPropertyName("offsetChars")] int OffsetChars,
    [property: JsonPropertyName("kind")] BreathKind Kind
);

/// <summary>
/// One Telugu narrator beat. The canonical body is what the LLM bake + voice
/// router both key off — the same beat must produce the same Telugu line and
/// the same TTS output bytes given the same seed.
/// </summary>
public sealed record TeluguNarratorBeat(
    [property: JsonPropertyName("beatId")] string BeatId,
    [property: JsonPropertyName("sourceLineEn")] string SourceLineEn,
    [property: JsonPropertyName("targetLineTe")] string TargetLineTe,
    [property: JsonPropertyName("cadence")] TeluguCadence Cadence,
    [property: JsonPropertyName("breathMarks")] IReadOnlyList<BreathMark> BreathMarks,
    [property: JsonPropertyName("targetDurationSec")] double TargetDurationSec,
    [property: JsonPropertyName("forbidNonNativeScript")] bool ForbidNonNativeScript
);

/// <summary>Result of a Telugu beat validation pass.
/// <c>Ok=true</c> ↔ <c>Reason=null</c>.
/// On failure, <c>Reason</c> always starts with the namespace
/// <c>VL.cog.dir.lang.te.poetry</c>.</summary>
public sealed record TeluguBeatValidationResult(
    [property: JsonPropertyName("ok")] bool Ok,
    [property: JsonPropertyName("reason")] string? Reason
);
