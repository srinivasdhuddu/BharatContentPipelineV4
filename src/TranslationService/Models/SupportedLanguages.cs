// Moved to SharedLibrary.Models. This file is now obsolete.

/// <summary>
/// Supported language codes for translation.
/// 10 Indian regional languages plus English (11 total), based on ISO 639-1 codes.
/// </summary>
public static class SupportedLanguages
{
    public const string English   = "en";
    public const string Hindi     = "hi";
    public const string Telugu    = "te";
    public const string Tamil     = "ta";
    public const string Kannada   = "kn";
    public const string Malayalam = "ml";
    public const string Bengali   = "bn";
    public const string Marathi   = "mr";
    public const string Gujarati  = "gu";
    public const string Odia      = "or";
    public const string Punjabi   = "pa";

    /// <summary>
    /// All supported language codes.
    /// </summary>
    public static readonly IReadOnlyList<string> All =
    [
        English, Hindi, Telugu, Tamil, Kannada,
        Malayalam, Bengali, Marathi, Gujarati, Odia, Punjabi
    ];

    /// <summary>
    /// Language display names mapped to codes.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, string> DisplayNames =
        new Dictionary<string, string>
        {
            { English,   "English" },
            { Hindi,     "Hindi (हिन्दी)" },
            { Telugu,    "Telugu (తెలుగు)" },
            { Tamil,     "Tamil (தமிழ்)" },
            { Kannada,   "Kannada (ಕನ್ನಡ)" },
            { Malayalam, "Malayalam (മലയാളം)" },
            { Bengali,   "Bengali (বাংলা)" },
            { Marathi,   "Marathi (मराठी)" },
            { Gujarati,  "Gujarati (ગુજરાતી)" },
            { Odia,      "Odia (ଓଡ଼ିଆ)" },
            { Punjabi,   "Punjabi (ਪੰਜਾਬੀ)" }
        };

    /// <summary>
    /// Validates whether the given code is a supported language.
    /// </summary>
    public static bool IsSupported(string code) =>
        All.Contains(code);
}
