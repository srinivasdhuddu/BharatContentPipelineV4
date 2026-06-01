namespace AssetFactoryService.Config;

/// <summary>
/// Maps language codes to variant numbers for channel differentiation.
/// Alternating assignments ensure adjacent channels use different scene image variants,
/// avoiding YouTube duplicate content flags across 11 language channels.
/// </summary>
public static class ChannelVariantMap
{
    /// <summary>
    /// Static mapping of language codes to variant numbers.
    /// Variant 1: Uses original camera angle + lighting from scene.
    /// Variant 2: Uses alternative camera angle + different time of day/lighting.
    /// </summary>
    private static readonly Dictionary<string, int> LanguageToVariant = new(StringComparer.OrdinalIgnoreCase)
    {
        { "en", 1 },  // English - Variant 1
        { "hi", 1 },  // Hindi - Variant 1
        { "te", 2 },  // Telugu - Variant 2
        { "ta", 1 },  // Tamil - Variant 1
        { "kn", 2 },  // Kannada - Variant 2
        { "ml", 1 },  // Malayalam - Variant 1
        { "bn", 2 },  // Bengali - Variant 2
        { "mr", 1 },  // Marathi - Variant 1
        { "gu", 2 },  // Gujarati - Variant 2
        { "or", 1 },  // Odia - Variant 1
        { "pa", 2 }   // Punjabi - Variant 2
    };

    /// <summary>
    /// Gets the variant number for the specified language channel.
    /// Returns 1 (primary variant) for unknown language codes.
    /// </summary>
    /// <param name="languageCode">ISO 639-1 language code (e.g., "en", "hi", "te")</param>
    /// <returns>Variant number (1 or 2) for scene image generation</returns>
    public static int GetVariantForChannel(string languageCode)
    {
        if (string.IsNullOrWhiteSpace(languageCode))
        {
            return 1;
        }

        return LanguageToVariant.TryGetValue(languageCode, out var variant)
            ? variant
            : 1;
    }

    /// <summary>
    /// Gets all supported language codes.
    /// </summary>
    public static IReadOnlyCollection<string> SupportedLanguages => LanguageToVariant.Keys;

    /// <summary>
    /// Checks if a language code is supported.
    /// </summary>
    public static bool IsSupported(string languageCode) =>
        !string.IsNullOrWhiteSpace(languageCode) && LanguageToVariant.ContainsKey(languageCode);
}
