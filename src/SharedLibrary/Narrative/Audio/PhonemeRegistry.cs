using System;
using System.Collections.Generic;
using System.Linq;
using SharedLibrary.Narrative.Multilingual;

namespace SharedLibrary.Narrative.Audio;

/// <summary>
/// BNOS Layer 8 / §H — phoneme-set facade over the <see cref="ILanguageProfileRegistry"/>.
///
/// <para>
/// The §H spec calls out a "PhonemeRegistry" living in <c>SharedLibrary.Narrative.Audio</c>.
/// Implementation-wise it's a thin read-only view onto <see cref="LanguageProfile.Phonemes"/>:
/// the inventory IS the language profile, but consumers (TTS adapters, lip-sync, viseme
/// mappers) prefer the audio-namespaced façade.
/// </para>
/// <para>
/// Pure / deterministic / no I/O. Same code → same set, byte-stable across calls.
/// </para>
/// </summary>
public sealed class PhonemeRegistry
{
    private readonly ILanguageProfileRegistry _languages;

    public PhonemeRegistry(ILanguageProfileRegistry languages)
    {
        _languages = languages ?? throw new ArgumentNullException(nameof(languages));
    }

    /// <summary>
    /// Convenience factory — wraps the embedded-defaults registry so callers without DI
    /// can grab the canonical phoneme sets.
    /// </summary>
    public static PhonemeRegistry WithEmbeddedDefaults() =>
        new(LanguageProfileRegistry.WithEmbeddedDefaults());

    /// <summary>Locked phoneme inventory for <paramref name="languageCode"/>.</summary>
    public IReadOnlyList<string> GetPhonemeSet(string languageCode) =>
        _languages.Get(languageCode).Phonemes;

    /// <summary>Locked silence symbol for <paramref name="languageCode"/>.</summary>
    public string GetSilencePhoneme(string languageCode) =>
        _languages.Get(languageCode).SilencePhoneme;

    /// <summary>
    /// Returns the subset of <paramref name="symbols"/> that are NOT in the language's
    /// inventory. Empty list ⇔ every symbol is recognised. Uses ordinal (case-sensitive)
    /// comparison — phoneme symbols are domain-locked uppercase tokens.
    /// </summary>
    public IReadOnlyList<string> FindUnknownSymbols(string languageCode, IEnumerable<string> symbols)
    {
        ArgumentNullException.ThrowIfNull(symbols);
        var inventory = new HashSet<string>(_languages.Get(languageCode).Phonemes, StringComparer.Ordinal);
        return symbols.Where(s => !inventory.Contains(s)).ToArray();
    }
}
