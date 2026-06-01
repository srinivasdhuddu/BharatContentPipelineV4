using System.Collections.Generic;

namespace SharedLibrary.Narrative.Multilingual;

/// <summary>
/// BNOS Layer 8 / §H — locked-per-language compilation profile.
///
/// <para>
/// Per master-doc §H ("Multilingual Compilation"), the same <c>NarrativeGraph</c> is
/// compiled into N languages by translating dialogue text + re-running phoneme alignment
/// per language. The set of recognised phonemes per language is locked here so that:
/// </para>
/// <list type="bullet">
///   <item>Adding a new language is a JSON-only PR (no code changes after Commit 10).</item>
///   <item>Per-language assets (TTS voices, lip-sync visemes) can validate against a
///         canonical inventory.</item>
///   <item>The deterministic phoneme generator can pick a language-appropriate silence
///         symbol and script-routing flag without runtime branching.</item>
/// </list>
/// <para>
/// Pure data; immutable; equality is by code (case-insensitive at lookup time).
/// </para>
/// </summary>
/// <param name="Code">BCP-47-ish code (e.g. <c>"en-IN"</c>, <c>"hi-IN"</c>, <c>"te-IN"</c>). Required, non-empty.</param>
/// <param name="DisplayName">Human-readable name (e.g. <c>"Hindi (हिन्दी)"</c>). Required, non-empty.</param>
/// <param name="Script">Script family (e.g. <c>"Latin"</c>, <c>"Devanagari"</c>, <c>"Telugu"</c>). Required, non-empty.</param>
/// <param name="IsRtl">True for right-to-left scripts (none of the initial 3, but locked into the schema).</param>
/// <param name="IsLatinScript">Convenience flag — Latin-script languages can use the byte-level
///   <see cref="Audio.DeterministicPhonemeGenerator"/> directly; non-Latin scripts may need
///   a Brahmic-aware generator in a future commit.</param>
/// <param name="SilencePhoneme">Symbol used for inter-word and trailing silence. Must appear in
///   <see cref="Phonemes"/>.</param>
/// <param name="Phonemes">Locked phoneme inventory for this language. Must be non-empty, contain
///   no duplicates (case-sensitive), and contain <see cref="SilencePhoneme"/>.</param>
public sealed record LanguageProfile(
    string Code,
    string DisplayName,
    string Script,
    bool IsRtl,
    bool IsLatinScript,
    string SilencePhoneme,
    IReadOnlyList<string> Phonemes);
