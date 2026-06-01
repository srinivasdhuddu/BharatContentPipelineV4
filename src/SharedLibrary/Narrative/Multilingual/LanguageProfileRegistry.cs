using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Narrative.Multilingual;

/// <summary>
/// BNOS §H — default <see cref="ILanguageProfileRegistry"/> seeded with the initial 3
/// locked profiles (<c>en-IN</c>, <c>hi-IN</c>, <c>te-IN</c>).
///
/// <para>
/// Per master-doc §H, the post-Commit 10 expansion path is "add one
/// <c>LanguageProfile.{code}.json</c> embedded resource per PR; no code changes". The
/// <see cref="WithEmbeddedDefaults"/> factory is the only place that names the initial
/// roster — once <see cref="DefaultEmbeddedCodes"/> grows, every new code becomes auto-loadable.
/// </para>
/// <para>
/// Thread-safe? No. Treat <see cref="Register"/> as composition-time wiring; do not call
/// it from request paths.
/// </para>
/// </summary>
public sealed class LanguageProfileRegistry : ILanguageProfileRegistry
{
    /// <summary>Initial locked roster. Hindi / English / Telugu — per §H Initial language set.</summary>
    public static readonly IReadOnlyList<string> DefaultEmbeddedCodes =
        new[] { "en-IN", "hi-IN", "te-IN" };

    private readonly Dictionary<string, LanguageProfile> _profiles =
        new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Build an empty registry (tests).</summary>
    public LanguageProfileRegistry() { }

    /// <summary>Build a registry pre-loaded with all <see cref="DefaultEmbeddedCodes"/>.</summary>
    public static LanguageProfileRegistry WithEmbeddedDefaults()
    {
        var reg = new LanguageProfileRegistry();
        foreach (var code in DefaultEmbeddedCodes)
        {
            reg.Register(LanguageProfileLoader.LoadEmbedded(code));
        }
        return reg;
    }

    /// <inheritdoc />
    public LanguageProfile Get(string languageCode)
    {
        if (string.IsNullOrWhiteSpace(languageCode))
            throw new ArgumentException("Language code must be non-empty.", nameof(languageCode));
        if (!_profiles.TryGetValue(languageCode, out var p))
            throw new KeyNotFoundException(
                $"No LanguageProfile registered for code '{languageCode}'. " +
                $"Known: [{string.Join(", ", AllCodes)}].");
        return p;
    }

    /// <inheritdoc />
    public bool TryGet(string languageCode, out LanguageProfile? profile)
    {
        profile = null;
        if (string.IsNullOrWhiteSpace(languageCode)) return false;
        if (_profiles.TryGetValue(languageCode, out var p)) { profile = p; return true; }
        return false;
    }

    /// <inheritdoc />
    public IReadOnlyList<string> AllCodes =>
        _profiles.Keys.OrderBy(k => k, StringComparer.OrdinalIgnoreCase).ToArray();

    /// <inheritdoc />
    public IReadOnlyList<LanguageProfile> AllProfiles =>
        _profiles.Values.OrderBy(v => v.Code, StringComparer.OrdinalIgnoreCase).ToArray();

    /// <inheritdoc />
    public void Register(LanguageProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        if (string.IsNullOrWhiteSpace(profile.Code))
            throw new ArgumentException("Profile.Code must be non-empty.", nameof(profile));
        _profiles[profile.Code] = profile;
    }
}
