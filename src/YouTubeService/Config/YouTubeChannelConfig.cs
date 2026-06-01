namespace YouTubeService.Config;

/// <summary>
/// Configuration for a single YouTube channel.
/// </summary>
public class YouTubeChannelInfo
{
    /// <summary>YouTube channel ID.</summary>
    public string ChannelId { get; set; } = string.Empty;

    /// <summary>Human-readable channel name.</summary>
    public string ChannelName { get; set; } = string.Empty;

    /// <summary>
    /// OAuth refresh token for this channel.
    /// Note: All channels are under the same Google account, so we use
    /// a single OAuth with channel switching via mine=true parameter.
    /// </summary>
    public string OAuthRefreshToken { get; set; } = string.Empty;

    /// <summary>
    /// Upload interval in hours for staggered publishing.
    /// Each channel has a different offset to avoid rate limits and
    /// spread content across time for better engagement.
    /// Offsets: en(T+0), hi(T+2h), te(T+5h), ta(T+8h), kn(T+11h), ml(T+14h), bn(T+17h), mr(T+20h), gu(T+23h), or(T+26h), pa(T+29h)
    /// </summary>
    public int UploadIntervalHours { get; set; }
}

/// <summary>
/// Static configuration mapping language codes to YouTube channel settings.
/// All 11 channels are linked to the same Google account but have different channel IDs.
/// Upload intervals are staggered to avoid coordinated pattern detection:
/// en(T+0), hi(T+2h), te(T+5h), ta(T+8h), kn(T+11h), ml(T+14h), bn(T+17h), mr(T+20h), gu(T+23h), or(T+26h), pa(T+29h)
/// </summary>
public static class YouTubeChannelConfig
{
    /// <summary>
    /// Channel configuration mapped by language code (ISO 639-1).
    /// Upload intervals are staggered across 11 channels spanning ~29 hours total cycle.
    /// </summary>
    private static readonly Dictionary<string, YouTubeChannelInfo> Channels = new(StringComparer.OrdinalIgnoreCase)
    {
        {
            "en", new YouTubeChannelInfo
            {
                ChannelId = "YOUR_ENGLISH_CHANNEL_ID",
                ChannelName = "English Channel",
                OAuthRefreshToken = "ENGLISH_OAUTH_REFRESH_TOKEN",
                UploadIntervalHours = 0  // T+0
            }
        },
        {
            "hi", new YouTubeChannelInfo
            {
                ChannelId = "YOUR_HINDI_CHANNEL_ID",
                ChannelName = "Hindi Channel",
                OAuthRefreshToken = "HINDI_OAUTH_REFRESH_TOKEN",
                UploadIntervalHours = 2  // T+2h
            }
        },
        {
            "te", new YouTubeChannelInfo
            {
                ChannelId = "YOUR_TELUGU_CHANNEL_ID",
                ChannelName = "Telugu Channel",
                OAuthRefreshToken = "TELUGU_OAUTH_REFRESH_TOKEN",
                UploadIntervalHours = 5  // T+5h
            }
        },
        {
            "ta", new YouTubeChannelInfo
            {
                ChannelId = "YOUR_TAMIL_CHANNEL_ID",
                ChannelName = "Tamil Channel",
                OAuthRefreshToken = "TAMIL_OAUTH_REFRESH_TOKEN",
                UploadIntervalHours = 8  // T+8h
            }
        },
        {
            "kn", new YouTubeChannelInfo
            {
                ChannelId = "YOUR_KANNADA_CHANNEL_ID",
                ChannelName = "Kannada Channel",
                OAuthRefreshToken = "KANNADA_OAUTH_REFRESH_TOKEN",
                UploadIntervalHours = 11  // T+11h
            }
        },
        {
            "ml", new YouTubeChannelInfo
            {
                ChannelId = "YOUR_MALAYALAM_CHANNEL_ID",
                ChannelName = "Malayalam Channel",
                OAuthRefreshToken = "MALAYALAM_OAUTH_REFRESH_TOKEN",
                UploadIntervalHours = 14  // T+14h
            }
        },
        {
            "bn", new YouTubeChannelInfo
            {
                ChannelId = "YOUR_BENGALI_CHANNEL_ID",
                ChannelName = "Bengali Channel",
                OAuthRefreshToken = "BENGALI_OAUTH_REFRESH_TOKEN",
                UploadIntervalHours = 17  // T+17h
            }
        },
        {
            "mr", new YouTubeChannelInfo
            {
                ChannelId = "YOUR_MARATHI_CHANNEL_ID",
                ChannelName = "Marathi Channel",
                OAuthRefreshToken = "MARATHI_OAUTH_REFRESH_TOKEN",
                UploadIntervalHours = 20  // T+20h
            }
        },
        {
            "gu", new YouTubeChannelInfo
            {
                ChannelId = "YOUR_GUJARATI_CHANNEL_ID",
                ChannelName = "Gujarati Channel",
                OAuthRefreshToken = "GUJARATI_OAUTH_REFRESH_TOKEN",
                UploadIntervalHours = 23  // T+23h
            }
        },
        {
            "or", new YouTubeChannelInfo
            {
                ChannelId = "YOUR_ODIA_CHANNEL_ID",
                ChannelName = "Odia Channel",
                OAuthRefreshToken = "ODIA_OAUTH_REFRESH_TOKEN",
                UploadIntervalHours = 26  // T+26h
            }
        },
        {
            "pa", new YouTubeChannelInfo
            {
                ChannelId = "YOUR_PUNJABI_CHANNEL_ID",
                ChannelName = "Punjabi Channel",
                OAuthRefreshToken = "PUNJABI_OAUTH_REFRESH_TOKEN",
                UploadIntervalHours = 29  // T+29h
            }
        }
    };

    /// <summary>
    /// Gets the channel configuration for the specified language code.
    /// </summary>
    /// <param name="languageCode">ISO 639-1 language code (e.g., "en", "hi", "te")</param>
    /// <returns>Channel configuration if found, null otherwise</returns>
    public static YouTubeChannelInfo? GetChannelConfig(string languageCode)
    {
        if (string.IsNullOrWhiteSpace(languageCode))
        {
            return null;
        }

        return Channels.TryGetValue(languageCode, out var config) ? config : null;
    }

    /// <summary>
    /// Gets all supported language codes.
    /// </summary>
    public static IReadOnlyCollection<string> SupportedLanguages => Channels.Keys;

    /// <summary>
    /// Gets all channel configurations.
    /// </summary>
    public static IReadOnlyDictionary<string, YouTubeChannelInfo> AllChannels => Channels;

    /// <summary>
    /// Checks if a language code has a configured channel.
    /// </summary>
    public static bool HasChannel(string languageCode) =>
        !string.IsNullOrWhiteSpace(languageCode) && Channels.ContainsKey(languageCode);

    /// <summary>
    /// Calculates the scheduled publish time for a channel based on its upload interval.
    /// </summary>
    /// <param name="languageCode">ISO 639-1 language code</param>
    /// <param name="baseTime">Base time to calculate offset from (typically the pipeline start time)</param>
    /// <returns>Scheduled publish time for this channel</returns>
    public static DateTime? GetScheduledPublishTime(string languageCode, DateTime baseTime)
    {
        var config = GetChannelConfig(languageCode);
        if (config == null)
        {
            return null;
        }

        return baseTime.AddHours(config.UploadIntervalHours);
    }
}
