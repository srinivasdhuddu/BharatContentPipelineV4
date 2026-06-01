// NAT.0 — NativityRegistry: single source of truth for the 11 supported cultures.
// Sister of LanguageConstants — but where LanguageConstants holds parallel dictionaries
// (one per attribute), this registry holds one Nativity record per Language so every
// callsite gets all attributes from a single lookup.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using SharedLibrary.Enums;

namespace SharedLibrary.Models.Nativity;

public static class NativityRegistry
{
    /// <summary>The 11 seeded entries — one per Language enum value. ImmutableArray for thread-safe reads.</summary>
    public static readonly ImmutableArray<Nativity> Entries =
    [
        new(Language.English,   "en", "eng", "English",   "English",   "Latin",      "en-US", TextDirection.LeftToRight, "US"),
        new(Language.Hindi,     "hi", "hin", "Hindi",     "हिन्दी",      "Devanagari", "hi-IN", TextDirection.LeftToRight, "IN"),
        new(Language.Telugu,    "te", "tel", "Telugu",    "తెలుగు",     "Telugu",     "te-IN", TextDirection.LeftToRight, "IN"),
        new(Language.Tamil,     "ta", "tam", "Tamil",     "தமிழ்",      "Tamil",      "ta-IN", TextDirection.LeftToRight, "IN"),
        new(Language.Kannada,   "kn", "kan", "Kannada",   "ಕನ್ನಡ",      "Kannada",    "kn-IN", TextDirection.LeftToRight, "IN"),
        new(Language.Malayalam, "ml", "mal", "Malayalam", "മലയാളം",   "Malayalam",  "ml-IN", TextDirection.LeftToRight, "IN"),
        new(Language.Bengali,   "bn", "ben", "Bengali",   "বাংলা",       "Bengali",    "bn-IN", TextDirection.LeftToRight, "IN"),
        new(Language.Marathi,   "mr", "mar", "Marathi",   "मराठी",       "Devanagari", "mr-IN", TextDirection.LeftToRight, "IN"),
        new(Language.Gujarati,  "gu", "guj", "Gujarati",  "ગુજરાતી",     "Gujarati",   "gu-IN", TextDirection.LeftToRight, "IN"),
        new(Language.Punjabi,   "pa", "pan", "Punjabi",   "ਪੰਜਾਬੀ",       "Gurmukhi",   "pa-IN", TextDirection.LeftToRight, "IN"),
        new(Language.Odia,      "or", "ori", "Odia",      "ଓଡ଼ିଆ",       "Odia",       "or-IN", TextDirection.LeftToRight, "IN"),
    ];

    private static readonly IReadOnlyDictionary<Language, Nativity> ByLanguage =
        Entries.ToDictionary(n => n.Language);

    private static readonly IReadOnlyDictionary<string, Nativity> ByIso639_1 =
        Entries.ToDictionary(n => n.Iso639_1, StringComparer.OrdinalIgnoreCase);

    private static readonly IReadOnlyDictionary<string, Nativity> ByIso639_3 =
        Entries.ToDictionary(n => n.Iso639_3, StringComparer.OrdinalIgnoreCase);

    /// <summary>Lookup by Language enum (every Language value has exactly one entry).</summary>
    public static Nativity For(Language language) =>
        ByLanguage.TryGetValue(language, out var n)
            ? n
            : throw new KeyNotFoundException(
                $"NativityRegistry has no entry for Language.{language}. Add a row to NativityRegistry.Entries.");

    /// <summary>Lookup by ISO 639-1 ("hi") or 639-3 ("hin"). Returns null if unknown.</summary>
    public static Nativity? TryFromIso(string isoCode)
    {
        if (string.IsNullOrWhiteSpace(isoCode)) return null;
        if (ByIso639_1.TryGetValue(isoCode, out var n1)) return n1;
        if (ByIso639_3.TryGetValue(isoCode, out var n3)) return n3;
        return null;
    }

    /// <summary>True if every Language enum value has a registry row. Drives the lint test.</summary>
    public static bool IsComplete()
    {
        var enumValues = Enum.GetValues<Language>();
        foreach (var lang in enumValues)
            if (!ByLanguage.ContainsKey(lang)) return false;
        return enumValues.Length == Entries.Length;
    }
}

/// <summary>Extension shortcut: <c>Language.Hindi.ToNativity()</c>.</summary>
public static class NativityExtensions
{
    public static Nativity ToNativity(this Language language) => NativityRegistry.For(language);
}
