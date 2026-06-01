// P1.11 — TTS provider coverage matrix for the canonical 11-language pipeline.
//
// Two-provider canon (audited 2026-05-14):
//   * Sarvam AI (cloud, paid) — primary; covers all 11 Language enum values.
//   * AI4Bharat Indic-TTS (local GPU sidecar) — secondary, multi-character
//     (multi-character; e.g. lead/companion/narrator); covers 11 same languages but is OPTIONAL
//     (Services:IndicTts sidecar health-probed at startup, falls back to
//     Sarvam if unreachable).
//
// This file is a pure-static lookup over the 11 Language enum entries that
// pins, per language: (Sarvam speaker id, Sarvam language-code, IndicTts
// language-code). It is the audit surface for the runbook + lint tests.
// No new IVoiceProvider interface (those already shipped in A.1).
//
// Reason-trace Ns: cinema.prelaunch.tts.

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using SharedLibrary.Enums;

namespace SharedLibrary.Voice;

/// <summary>
/// P1.11 — one row of the TTS coverage matrix: pins per-language Sarvam +
/// IndicTts wiring. Pure data; mirrors the dictionaries in
/// <c>VoiceService.Services.SarvamVoiceService</c>.
/// </summary>
public sealed record TtsLanguageCoverage(
    Language Language,
    string   Iso639_1,
    string   SarvamSpeakerId,
    string   SarvamLanguageCode,
    string   IndicTtsLanguageCode,
    bool     SarvamAvailable,
    bool     IndicTtsAvailable);

/// <summary>
/// P1.11 — coverage matrix for the canonical 11-language pipeline. Pure
/// static. The data is locked here so charter lint can assert (a) every
/// <see cref="Language"/> enum value has a row, (b) Telugu specifically
/// has the Sarvam speaker <c>vidya</c> pinned, (c) Sarvam codes match
/// <c>te-IN</c> shape, (d) IndicTts codes match <c>tel</c> shape.
/// </summary>
public static class TtsProviderCoverage
{
    public const string Ns = "cinema.prelaunch.tts";
    public const int ExpectedCount = 11;

    /// <summary>
    /// Locked coverage rows — mirrors <c>SarvamVoiceService.IndicLanguageVoices</c>
    /// and <c>SarvamLanguageCodes</c>. IndicTts uses ISO-639-3 codes per the
    /// AI4Bharat Indic-Parler-TTS contract.
    /// </summary>
    public static readonly ImmutableArray<TtsLanguageCoverage> Rows =
    [
        new(Language.English,   "en", "arya",     "en-IN", "eng", true, true),
        new(Language.Hindi,     "hi", "abhilash", "hi-IN", "hin", true, true),
        new(Language.Telugu,    "te", "vidya",    "te-IN", "tel", true, true),
        new(Language.Tamil,     "ta", "manisha",  "ta-IN", "tam", true, true),
        new(Language.Kannada,   "kn", "arya",     "kn-IN", "kan", true, true),
        new(Language.Malayalam, "ml", "vidya",    "ml-IN", "mal", true, true),
        new(Language.Bengali,   "bn", "anushka",  "bn-IN", "ben", true, true),
        new(Language.Marathi,   "mr", "manisha",  "mr-IN", "mar", true, true),
        new(Language.Gujarati,  "gu", "arya",     "gu-IN", "guj", true, true),
        new(Language.Punjabi,   "pa", "anushka",  "pa-IN", "pan", true, true),
        new(Language.Odia,      "or", "manisha",  "od-IN", "ori", true, true),
    ];

    private static readonly IReadOnlyDictionary<Language, TtsLanguageCoverage> ByLanguage =
        Rows.ToDictionary(r => r.Language);

    /// <summary>Lookup the coverage row for a language. Throws on unknown.</summary>
    public static TtsLanguageCoverage For(Language language) =>
        ByLanguage.TryGetValue(language, out var r)
            ? r
            : throw new KeyNotFoundException(
                $"{Ns}|coverage-missing|{language}");

    /// <summary>List languages with no real Sarvam wiring (currently zero).</summary>
    public static IReadOnlyList<Language> ListMissingSarvam()
        => Rows.Where(r => !r.SarvamAvailable).Select(r => r.Language).ToList();

    /// <summary>List languages with no real IndicTts wiring (currently zero).</summary>
    public static IReadOnlyList<Language> ListMissingIndicTts()
        => Rows.Where(r => !r.IndicTtsAvailable).Select(r => r.Language).ToList();

    /// <summary>True iff every <see cref="Language"/> enum value has a row + Sarvam wired.</summary>
    public static bool IsSarvamComplete()
    {
        foreach (var lang in System.Enum.GetValues<Language>())
            if (!ByLanguage.TryGetValue(lang, out var r) || !r.SarvamAvailable) return false;
        return true;
    }
}
