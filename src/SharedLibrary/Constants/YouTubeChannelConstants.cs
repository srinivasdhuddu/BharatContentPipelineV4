using Microsoft.Extensions.Configuration;
using SharedLibrary.Enums;

namespace SharedLibrary.Constants;

/// <summary>
/// YouTube channel configuration constants for all 11 Indian language channels.
/// Channel credentials should be stored in environment variables or secure vault.
/// </summary>
public static class YouTubeChannelConstants
{
    /// <summary>
    /// Channel configuration entry with placeholders for credentials.
    /// </summary>
    public record YouTubeChannelEntry
    {
        public required string LanguageCode { get; init; }
        public required Language Language { get; init; }
        public required string ChannelName { get; init; }
        public required int UploadOffsetHours { get; init; }
        
        // These should be loaded from environment/config
        public string? ChannelId { get; init; }
        public string? OAuthClientId { get; init; }
        public string? OAuthClientSecret { get; init; }
        public string? OAuthRefreshToken { get; init; }
    }
    
    /// <summary>
    /// Environment variable prefix for channel configuration.
    /// Format: YOUTUBE_{LANGUAGE}_CHANNEL_ID, YOUTUBE_{LANGUAGE}_CLIENT_ID, etc.
    /// </summary>
    public const string EnvVarPrefix = "YOUTUBE_";
    
    /// <summary>
    /// Base channel configurations with upload timing offsets.
    /// Staggered: en(T+0), hi(T+2h), te(T+5h), ta(T+8h), kn(T+11h), ml(T+14h), bn(T+17h), mr(T+20h), gu(T+23h), or(T+26h), pa(T+29h)
    /// </summary>
    public static readonly Dictionary<Language, YouTubeChannelEntry> Channels = new()
    {
        [Language.English] = new YouTubeChannelEntry
        {
            LanguageCode = "en",
            Language = Language.English,
            ChannelName = "English Channel",
            UploadOffsetHours = 0
        },
        [Language.Hindi] = new YouTubeChannelEntry
        {
            LanguageCode = "hi",
            Language = Language.Hindi,
            ChannelName = "Hindi Channel",
            UploadOffsetHours = 2
        },
        [Language.Telugu] = new YouTubeChannelEntry
        {
            LanguageCode = "te",
            Language = Language.Telugu,
            ChannelName = "Telugu Channel",
            UploadOffsetHours = 5
        },
        [Language.Tamil] = new YouTubeChannelEntry
        {
            LanguageCode = "ta",
            Language = Language.Tamil,
            ChannelName = "Tamil Channel",
            UploadOffsetHours = 8
        },
        [Language.Kannada] = new YouTubeChannelEntry
        {
            LanguageCode = "kn",
            Language = Language.Kannada,
            ChannelName = "Kannada Channel",
            UploadOffsetHours = 11
        },
        [Language.Malayalam] = new YouTubeChannelEntry
        {
            LanguageCode = "ml",
            Language = Language.Malayalam,
            ChannelName = "Malayalam Channel",
            UploadOffsetHours = 14
        },
        [Language.Bengali] = new YouTubeChannelEntry
        {
            LanguageCode = "bn",
            Language = Language.Bengali,
            ChannelName = "Bengali Channel",
            UploadOffsetHours = 17
        },
        [Language.Marathi] = new YouTubeChannelEntry
        {
            LanguageCode = "mr",
            Language = Language.Marathi,
            ChannelName = "Marathi Channel",
            UploadOffsetHours = 20
        },
        [Language.Gujarati] = new YouTubeChannelEntry
        {
            LanguageCode = "gu",
            Language = Language.Gujarati,
            ChannelName = "Gujarati Channel",
            UploadOffsetHours = 23
        },
        [Language.Odia] = new YouTubeChannelEntry
        {
            LanguageCode = "or",
            Language = Language.Odia,
            ChannelName = "Odia Channel",
            UploadOffsetHours = 26
        },
        [Language.Punjabi] = new YouTubeChannelEntry
        {
            LanguageCode = "pa",
            Language = Language.Punjabi,
            ChannelName = "Punjabi Channel",
            UploadOffsetHours = 29
        }
    };
    
    /// <summary>
    /// Check if channel credentials are configured for a language from environment.
    /// </summary>
    public static (bool isConfigured, List<string> missingFields) CheckChannelConfig(Language language, IConfiguration? config = null)
    {
        var missingFields = new List<string>();
        var langCode = Channels[language].LanguageCode.ToUpperInvariant();

        string? channelId = config != null ? config[$"{EnvVarPrefix}{langCode}_CHANNEL_ID"] : null;
        channelId ??= Environment.GetEnvironmentVariable($"{EnvVarPrefix}{langCode}_CHANNEL_ID");

        string? clientId = config != null ? config[$"{EnvVarPrefix}{langCode}_CLIENT_ID"] : null;
        clientId ??= Environment.GetEnvironmentVariable($"{EnvVarPrefix}{langCode}_CLIENT_ID");

        string? clientSecret = config != null ? config[$"{EnvVarPrefix}{langCode}_CLIENT_SECRET"] : null;
        clientSecret ??= Environment.GetEnvironmentVariable($"{EnvVarPrefix}{langCode}_CLIENT_SECRET");

        string? refreshToken = config != null ? config[$"{EnvVarPrefix}{langCode}_REFRESH_TOKEN"] : null;
        refreshToken ??= Environment.GetEnvironmentVariable($"{EnvVarPrefix}{langCode}_REFRESH_TOKEN");

        if (string.IsNullOrEmpty(channelId) || channelId.StartsWith("YOUR_"))
            missingFields.Add("Channel ID");
        if (string.IsNullOrEmpty(clientId))
            missingFields.Add("OAuth Client ID");
        if (string.IsNullOrEmpty(clientSecret))
            missingFields.Add("OAuth Client Secret");
        if (string.IsNullOrEmpty(refreshToken) || refreshToken.Contains("PLACEHOLDER") || refreshToken.Contains("_OAUTH_"))
            missingFields.Add("OAuth Refresh Token");

        return (missingFields.Count == 0, missingFields);
    }
    
    /// <summary>
    /// Get the channel name for a language.
    /// </summary>
    public static string GetChannelName(Language language) => 
        Channels.TryGetValue(language, out var entry) ? entry.ChannelName : $"{language} Channel";
    
    /// <summary>
    /// Get the environment variable names needed for a language's channel config.
    /// </summary>
    public static List<string> GetRequiredEnvVars(Language language)
    {
        var langCode = Channels[language].LanguageCode.ToUpperInvariant();
        return new List<string>
        {
            $"{EnvVarPrefix}{langCode}_CHANNEL_ID",
            $"{EnvVarPrefix}{langCode}_CLIENT_ID",
            $"{EnvVarPrefix}{langCode}_CLIENT_SECRET",
            $"{EnvVarPrefix}{langCode}_REFRESH_TOKEN"
        };
    }
}
