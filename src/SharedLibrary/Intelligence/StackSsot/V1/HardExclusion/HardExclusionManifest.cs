// Bharat Cinema OS · Tier 2.23 · StackSsot rules 6–9 (Hard Exclusions).
//
// Substrate for Law-6 hard-exclusion rules deferred from StackSsotGate
// (which owns 1–5,10). Rules:
//   6 — No AI music generation (Suno/Udio/MusicGen/Stable-Audio/
//       AudioCraft/Riffusion) anywhere in production code.
//   7 — No cloud-only TTS primary (ElevenLabs/OpenAI-TTS/Google-Cloud-
//       TTS) unless adjacent to the `// LAW-6-FALLBACK-OK` marker.
//   8 — No LLM decider (OpenAI/Claude/Llama/GPT) outside narrator/**.
//   9 — `Topaz` references retired or marked `[Obsolete]` post BE-4 BU.
//
// This layer ships the receipt+signer substrate. A future tier wires it
// to an actual Roslyn analyzer that emits violations. For now, the
// signer is hand-fed violation reports and seals a manifest.

namespace SharedLibrary.Intelligence.StackSsot.V1.HardExclusion;

public enum HardExclusionCategory
{
    Rule6_AiMusicGen        = 6,
    Rule7_CloudTtsPrimary   = 7,
    Rule8_LlmDeciderOutsideNarrator = 8,
    Rule9_RetiredUpscalerTopaz      = 9,
}

public sealed record HardExclusionViolation(
    HardExclusionCategory Category,
    int                   CategoryOrdinal,
    string                FilePath,
    int                   LineNumber,
    string                ViolatingSnippet);

public sealed record HardExclusionManifest(
    string                              Schema,
    string                              ScanRootRelative,
    string                              FixedUtcIso,
    System.Collections.Generic.IReadOnlyList<HardExclusionViolation> Violations,
    int                                 ViolationCount,
    string                              ViolationListHashBlake2b,
    string                              ManifestHashBlake2b,
    string                              SignatureHex)
{
    public const string SchemaTag       = "cinema.stack.law6.hex.manifest.v1";
    public const string FallbackMarker  = "// LAW-6-FALLBACK-OK";
    public const string FixedUtcIsoLock = "2026-05-04T12:00:00Z";

    public static readonly System.Collections.Generic.IReadOnlyList<int> LockedRuleOrdinals
        = new[] { 6, 7, 8, 9 };
}
