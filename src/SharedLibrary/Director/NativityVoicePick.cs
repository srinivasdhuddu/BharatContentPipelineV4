// BCOS-D3 — Voice nativity routing primitives.
//
// The original pilot defaulted to English-everything. Bharat Cinema OS Film #1 needs
// a voice picked DETERMINISTICALLY from the sequence's cultural-lane stack +
// the speaker role. If no eligible entry exists in the catalog, the router
// MUST refuse — never silently substitute. That refusal is itself a charter
// reason-trace string under VL.cog.dir.voice.router.
//
// This file ships records + interface + result type only. The default
// implementation lives in StaticNativityVoiceRouter.cs.

using System.Text.Json.Serialization;

namespace SharedLibrary.Director;

/// <summary>Who is speaking — drives both register and provider eligibility.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum SpeakerRole
{
    /// <summary>Inner-monologue / off-screen narrator (Telugu poet voice for Film #1).</summary>
    NarratorInner = 0,
    /// <summary>On-screen lead character speaking diegetically (e.g. Ethan / Hero).</summary>
    OnScreenLead = 1,
    /// <summary>On-screen supporting character.</summary>
    OnScreenSupporting = 2,
    /// <summary>Crowd / ambience / non-named.</summary>
    Crowd = 3
}

/// <summary>One row of the voice catalog the router consults.
/// Catalog ORDER is meaningful — the first eligible entry wins
/// (deterministic, no scoring loops).</summary>
public sealed record VoiceCatalogEntry(
    [property: JsonPropertyName("providerId")] string ProviderId,    // LAW-6-FALLBACK-OK: e.g. "sarvam" | "elevenlabs" | "indictts" | "coqui-xtts-v2"
    [property: JsonPropertyName("voiceId")] string VoiceId,          // provider-scoped voice handle
    [property: JsonPropertyName("languageTag")] string LanguageTag,  // BCP-47, e.g. "te-IN"
    [property: JsonPropertyName("role")] SpeakerRole Role,
    [property: JsonPropertyName("displayLabel")] string DisplayLabel
);

/// <summary>Request to route one beat to a voice.</summary>
public sealed record VoicePickRequest(
    [property: JsonPropertyName("shotIndex")] int ShotIndex,
    [property: JsonPropertyName("beatId")] string BeatId,
    [property: JsonPropertyName("role")] SpeakerRole Role,
    [property: JsonPropertyName("preferredLanguageTag")] string PreferredLanguageTag,
    [property: JsonPropertyName("culturalLanes")] CulturalLaneStack CulturalLanes
);

/// <summary>The chosen provider+voice for the request.</summary>
public sealed record VoicePick(
    [property: JsonPropertyName("providerId")] string ProviderId,
    [property: JsonPropertyName("voiceId")] string VoiceId,
    [property: JsonPropertyName("languageTag")] string LanguageTag,
    [property: JsonPropertyName("displayLabel")] string DisplayLabel,
    [property: JsonPropertyName("reason")] string Reason  // namespace-prefixed match trace
);

/// <summary>Discriminated result. <c>Ok=true</c> ↔ <c>Pick != null</c> ↔ <c>Reason=null</c>.
/// On refusal, <c>Reason</c> always begins with VL.cog.dir.voice.router.</summary>
public sealed record VoicePickResult(
    [property: JsonPropertyName("ok")] bool Ok,
    [property: JsonPropertyName("pick")] VoicePick? Pick,
    [property: JsonPropertyName("reason")] string? Reason
);

/// <summary>Routes a VoicePickRequest against a catalog. Implementations MUST
/// be deterministic (same request + same catalog → same result) and MUST
/// refuse rather than silently substitute when no entry matches.</summary>
public interface INativityVoiceRouter
{
    VoicePickResult Resolve(VoicePickRequest request, IReadOnlyList<VoiceCatalogEntry> catalog);
}
