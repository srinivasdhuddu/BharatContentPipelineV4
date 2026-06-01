using System.Collections.Generic;

namespace SharedLibrary.Narrative.Multilingual;

/// <summary>
/// BNOS §H — registry of loaded <see cref="LanguageProfile"/> instances.
///
/// <para>
/// Lookup is case-insensitive on the language code (so <c>"en-IN"</c> and <c>"EN-IN"</c>
/// resolve to the same profile). Adding a language at runtime is supported via
/// <see cref="Register(LanguageProfile)"/> for tests and feature-flagged rollouts; the
/// shipping default registry contains only the locked initial 3 profiles
/// (<c>en-IN</c>, <c>hi-IN</c>, <c>te-IN</c>).
/// </para>
/// </summary>
public interface ILanguageProfileRegistry
{
    /// <summary>Resolve a profile by code. Throws <see cref="System.Collections.Generic.KeyNotFoundException"/> on miss.</summary>
    LanguageProfile Get(string languageCode);

    /// <summary>True iff a profile exists for <paramref name="languageCode"/>.</summary>
    bool TryGet(string languageCode, out LanguageProfile? profile);

    /// <summary>All registered language codes, sorted ascending (case-insensitive ordinal).</summary>
    IReadOnlyList<string> AllCodes { get; }

    /// <summary>All registered profiles, ordered by code.</summary>
    IReadOnlyList<LanguageProfile> AllProfiles { get; }

    /// <summary>Register or replace a profile (used by tests; production builds load embedded only).</summary>
    void Register(LanguageProfile profile);
}
