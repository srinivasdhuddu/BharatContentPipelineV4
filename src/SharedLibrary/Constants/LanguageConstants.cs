using SharedLibrary.Enums;
using SharedLibrary.Models.Nativity;

namespace SharedLibrary.Constants;

public static class LanguageConstants
{
    /// <summary>Human-readable display names per language (used by LLM prompts + YouTube metadata).</summary>
    public static readonly IReadOnlyDictionary<Language, string> LanguageDisplayNames =
        new Dictionary<Language, string>
        {
            { Language.English,   "English" },
            { Language.Hindi,     "Hindi (हिन्दी)" },
            { Language.Telugu,    "Telugu (తెలుగు)" },
            { Language.Tamil,     "Tamil (தமிழ்)" },
            { Language.Kannada,   "Kannada (ಕನ್ನಡ)" },
            { Language.Malayalam, "Malayalam (മലയാളം)" },
            { Language.Bengali,   "Bengali (বাংলা)" },
            { Language.Marathi,   "Marathi (मराठी)" },
            { Language.Gujarati,  "Gujarati (ગુજરાતી)" },
            { Language.Punjabi,   "Punjabi (ਪੰਜਾਬੀ)" },
            { Language.Odia,      "Odia (ଓଡ଼ିଆ)" }
        };

    /// <summary>ElevenLabs multilingual_v2 language codes.</summary> // LAW-6-FALLBACK-OK
    public static readonly IReadOnlyDictionary<Language, string> ElevenLabsLanguageCodes = // LAW-6-FALLBACK-OK
        new Dictionary<Language, string>
        {
            { Language.English,   "en" },
            { Language.Hindi,     "hi" },
            { Language.Telugu,    "te" },
            { Language.Tamil,     "ta" },
            { Language.Kannada,   "kn" },
            { Language.Malayalam, "ml" },
            { Language.Bengali,   "bn" },
            { Language.Marathi,   "mr" },
            { Language.Gujarati,  "gu" },
            { Language.Punjabi,   "pa" },
            { Language.Odia,      "or" }
        };

    /// <summary>YouTube channel IDs per language (fill after channel creation).</summary>
    public static readonly IReadOnlyDictionary<Language, string> YouTubeChannelIds =
        new Dictionary<Language, string>
        {
            { Language.English,   "YOUR_ENGLISH_CHANNEL_ID" },
            { Language.Hindi,     "YOUR_HINDI_CHANNEL_ID" },
            { Language.Telugu,    "YOUR_TELUGU_CHANNEL_ID" },
            { Language.Tamil,     "YOUR_TAMIL_CHANNEL_ID" },
            { Language.Kannada,   "YOUR_KANNADA_CHANNEL_ID" },
            { Language.Malayalam, "YOUR_MALAYALAM_CHANNEL_ID" },
            { Language.Bengali,   "YOUR_BENGALI_CHANNEL_ID" },
            { Language.Marathi,   "YOUR_MARATHI_CHANNEL_ID" },
            { Language.Gujarati,  "YOUR_GUJARATI_CHANNEL_ID" },
            { Language.Punjabi,   "YOUR_PUNJABI_CHANNEL_ID" },
            { Language.Odia,      "YOUR_ODIA_CHANNEL_ID" }
        };

    /// <summary>HeyGen avatar IDs per language (use language-specific avatars when available).</summary>
    public static readonly IReadOnlyDictionary<Language, string> HeyGenAvatarIds =
        new Dictionary<Language, string>
        {
            { Language.English,   "YOUR_ENGLISH_AVATAR_ID" },
            { Language.Hindi,     "YOUR_HINDI_AVATAR_ID" },
            { Language.Telugu,    "YOUR_TELUGU_AVATAR_ID" },
            { Language.Tamil,     "YOUR_TAMIL_AVATAR_ID" },
            { Language.Kannada,   "YOUR_KANNADA_AVATAR_ID" },
            { Language.Malayalam, "YOUR_MALAYALAM_AVATAR_ID" },
            { Language.Bengali,   "YOUR_BENGALI_AVATAR_ID" },
            { Language.Marathi,   "YOUR_MARATHI_AVATAR_ID" },
            { Language.Gujarati,  "YOUR_GUJARATI_AVATAR_ID" },
            { Language.Punjabi,   "YOUR_PUNJABI_AVATAR_ID" },
            { Language.Odia,      "YOUR_ODIA_AVATAR_ID" }
        };

    /// <summary>All 11 languages in the pipeline.</summary>
    public static readonly Language[] AllLanguages =
    [
        Language.English, Language.Hindi, Language.Telugu, Language.Tamil,
        Language.Kannada, Language.Malayalam, Language.Bengali, Language.Marathi,
        Language.Gujarati, Language.Punjabi, Language.Odia
    ];

    /// <summary>Get the ISO language code for a language.</summary>
    /// <remarks>NAT.1 — delegates to <see cref="NativityRegistry"/>; ElevenLabsLanguageCodes is
    /// kept above for backwards compatibility but the canonical source is the registry.</remarks>
    public static string GetCode(Language language)
    {
        return NativityRegistry.For(language).Iso639_1;
    }

    /// <summary>Get the display name for a language.</summary>
    /// <remarks>NAT.1 — delegates to <see cref="NativityRegistry"/> and returns the
    /// "EnglishName (NativeName)" composite for non-English to preserve the existing
    /// LLM-prompt + YouTube-metadata format.</remarks>
    public static string GetDisplayName(Language language)
    {
        var nat = NativityRegistry.For(language);
        return nat.Language == Language.English
            ? nat.EnglishName
            : $"{nat.EnglishName} ({nat.NativeName})";
    }
}
