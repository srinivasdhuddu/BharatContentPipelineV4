using System.Text.Json;
using BgmService.Config;
using SharedLibrary.Models;

namespace BgmService.Services;

/// <summary>
/// Service for fetching royalty-free background music from Pixabay Music API.
/// Implements caching to avoid redundant downloads.
/// </summary>
public class PixabayMusicService : IBackgroundMusicService
{
    private readonly HttpClient _httpClient;
    private readonly string _pixabayApiKey;
    private readonly string _bgmLibraryPath;
    private const string PixabayMusicEndpoint = "https://pixabay.com/api/music/";

    /// <summary>Minimum allowed duration in seconds for any music track.</summary>
    private const int MinDurationSeconds = 30;

    /// <summary>Duration lower bound ratio (80% of target duration).</summary>
    private const double DurationLowerBoundRatio = 0.8;

    /// <summary>Duration upper bound ratio (150% of target duration).</summary>
    private const double DurationUpperBoundRatio = 1.5;

    public PixabayMusicService(HttpClient httpClient, string pixabayApiKey, string bgmLibraryPath = @"C:\BharatPipeline\media\bgm\library")
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        _pixabayApiKey = pixabayApiKey ?? throw new ArgumentNullException(nameof(pixabayApiKey));
        _bgmLibraryPath = bgmLibraryPath ?? throw new ArgumentNullException(nameof(bgmLibraryPath));
    }

    /// <summary>
    /// Fetches a background music track based on niche, mood, and duration requirements.
    /// Uses NicheMusicProfiles to get search keywords, filters by duration, and caches downloads.
    /// </summary>
    public async Task<BGMTrack> GetBackgroundMusicAsync(BGMRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        // Get search keywords from NicheMusicProfiles
        var searchQuery = NicheMusicProfiles.GetSearchKeywords(request.Niche, request.Mood);

        // Append preferred instruments if specified
        if (!string.IsNullOrWhiteSpace(request.PreferredInstruments))
        {
            searchQuery = $"{searchQuery} {request.PreferredInstruments}";
        }

        // Search Pixabay Music API
        var tracks = await SearchPixabayMusicAsync(searchQuery, request.DurationSeconds);

        if (tracks.Count == 0)
        {
            throw new InvalidOperationException($"No music tracks found for query: {searchQuery}");
        }

        // Find best duration match - prefer tracks close to requested duration
        var bestMatch = tracks
            .OrderBy(t => Math.Abs(t.Duration - request.DurationSeconds))
            .First();

        // Download and cache the track
        var localPath = await DownloadAndCacheTrackAsync(bestMatch);

        return new BGMTrack
        {
            // Generate deterministic TrackId from Pixabay ID using MD5 hash for consistency with caching
            TrackId = GenerateDeterministicGuid(bestMatch.PixabayId),
            TrackName = bestMatch.TrackName,
            AudioFilePath = localPath,
            AudioUrl = bestMatch.AudioUrl,
            Duration = bestMatch.Duration,
            Mood = request.Mood,
            Source = "Pixabay",
            LicenseInfo = "Pixabay License - Free for commercial use, no attribution required",
            Tags = bestMatch.Tags
        };
    }

    /// <summary>
    /// Generates a deterministic GUID from a Pixabay track ID.
    /// Uses consistent hashing to ensure same track always gets same GUID.
    /// </summary>
    private static Guid GenerateDeterministicGuid(long pixabayId)
    {
        var bytes = System.Security.Cryptography.MD5.HashData(BitConverter.GetBytes(pixabayId));
        return new Guid(bytes);
    }

    /// <summary>
    /// Searches Pixabay Music API with the given query and duration filter.
    /// </summary>
    private async Task<List<PixabayTrackInfo>> SearchPixabayMusicAsync(string query, int targetDurationSeconds)
    {
        // Calculate duration range using configured ratios
        var minDuration = Math.Max(MinDurationSeconds, (int)(targetDurationSeconds * DurationLowerBoundRatio));
        var maxDuration = (int)(targetDurationSeconds * DurationUpperBoundRatio);

        var requestUrl = $"{PixabayMusicEndpoint}?key={_pixabayApiKey}&q={Uri.EscapeDataString(query)}&min_duration={minDuration}&max_duration={maxDuration}";

        var response = await _httpClient.GetAsync(requestUrl);
        response.EnsureSuccessStatusCode();

        var jsonContent = await response.Content.ReadAsStringAsync();
        using var document = JsonDocument.Parse(jsonContent);

        var tracks = new List<PixabayTrackInfo>();

        if (document.RootElement.TryGetProperty("hits", out var hitsArray))
        {
            foreach (var hit in hitsArray.EnumerateArray())
            {
                var trackInfo = ParseTrackFromJson(hit);
                if (trackInfo != null)
                {
                    tracks.Add(trackInfo);
                }
            }
        }

        return tracks;
    }

    /// <summary>
    /// Parses a Pixabay track from JSON response.
    /// </summary>
    private static PixabayTrackInfo? ParseTrackFromJson(JsonElement hit)
    {
        try
        {
            var trackId = hit.GetProperty("id").GetInt64();
            var title = hit.TryGetProperty("title", out var titleProp) ? titleProp.GetString() ?? "Unknown" : "Unknown";
            var duration = hit.TryGetProperty("duration", out var durationProp) ? durationProp.GetInt32() : 0;
            var audioUrl = hit.TryGetProperty("audio", out var audioProp) ? audioProp.GetString() ?? string.Empty : string.Empty;

            // Extract tags
            var tags = new List<string>();
            if (hit.TryGetProperty("tags", out var tagsProp))
            {
                var tagsString = tagsProp.GetString();
                if (!string.IsNullOrWhiteSpace(tagsString))
                {
                    tags = tagsString.Split(',').Select(t => t.Trim()).ToList();
                }
            }

            if (string.IsNullOrEmpty(audioUrl))
            {
                return null;
            }

            return new PixabayTrackInfo
            {
                PixabayId = trackId,
                TrackName = title,
                Duration = duration,
                AudioUrl = audioUrl,
                Tags = tags
            };
        }
        catch (JsonException)
        {
            // JSON parsing failure - track data doesn't match expected format
            return null;
        }
    }

    /// <summary>
    /// Downloads and caches the track to local library if not already cached.
    /// </summary>
    private async Task<string> DownloadAndCacheTrackAsync(PixabayTrackInfo trackInfo)
    {
        // Ensure library directory exists
        Directory.CreateDirectory(_bgmLibraryPath);

        var localPath = Path.Combine(_bgmLibraryPath, $"{trackInfo.PixabayId}.mp3");

        // Check if already cached
        if (File.Exists(localPath))
        {
            return localPath;
        }

        // Download the track
        var audioData = await _httpClient.GetByteArrayAsync(trackInfo.AudioUrl);
        await File.WriteAllBytesAsync(localPath, audioData);

        return localPath;
    }

    /// <summary>
    /// Internal class for holding Pixabay track metadata during processing.
    /// </summary>
    private sealed class PixabayTrackInfo
    {
        public long PixabayId { get; init; }
        public string TrackName { get; init; } = string.Empty;
        public int Duration { get; init; }
        public string AudioUrl { get; init; } = string.Empty;
        public List<string> Tags { get; init; } = [];
    }
}
