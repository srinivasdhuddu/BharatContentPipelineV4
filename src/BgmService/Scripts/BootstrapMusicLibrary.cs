using System.Text.Json;
using BgmService.Config;
using SharedLibrary.Models;

namespace BgmService.Scripts;

/// <summary>
/// Console script to bootstrap the local music library.
/// Downloads 3 Pixabay tracks for each (niche × mood) combination.
/// Run once during initial setup to seed the library.
/// 
/// Usage: dotnet run --project MediaService -- bootstrap-music
/// </summary>
public static class BootstrapMusicLibrary
{
    /// <summary>Number of tracks to download per (niche, mood) combination.</summary>
    private const int TracksPerCombination = 3;

    /// <summary>Default target duration for music tracks in seconds.</summary>
    private const int DefaultTargetDurationSeconds = 120;

    /// <summary>Default path for the local BGM library.</summary>
    private const string DefaultLibraryPath = @"C:\BharatPipeline\media\bgm\library";

    private const string PixabayMusicEndpoint = "https://pixabay.com/api/music/";

    /// <summary>
    /// Runs the bootstrap process to populate the local music library.
    /// Downloads 3 tracks for each (niche × mood) combination from Pixabay.
    /// </summary>
    /// <param name="apiKey">Pixabay API key</param>
    /// <param name="libraryPath">Optional custom library path (defaults to C:\BharatPipeline\media\bgm\library)</param>
    public static async Task RunAsync(string apiKey, string? libraryPath = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(apiKey, nameof(apiKey));

        var targetPath = libraryPath ?? DefaultLibraryPath;

        Console.WriteLine("=== BharatPipeline BGM Library Bootstrap ===");
        Console.WriteLine($"Library Path: {targetPath}");
        Console.WriteLine($"Tracks per combination: {TracksPerCombination}");
        Console.WriteLine();

        // Ensure library directory exists
        Directory.CreateDirectory(targetPath);

        var niches = Enum.GetValues<ContentNiche>();
        var moods = Enum.GetValues<MoodKeyword>();

        var totalCombinations = niches.Length * moods.Length;
        var totalTracks = totalCombinations * TracksPerCombination;

        Console.WriteLine($"Niches: {niches.Length}, Moods: {moods.Length}");
        Console.WriteLine($"Total combinations: {totalCombinations}");
        Console.WriteLine($"Total tracks to download: {totalTracks}");
        Console.WriteLine();

        using var httpClient = new HttpClient();
        var downloadedCount = 0;
        var skippedCount = 0;
        var failedCount = 0;

        foreach (var niche in niches)
        {
            foreach (var mood in moods)
            {
                Console.WriteLine($"Processing: {niche} × {mood}");

                try
                {
                    var downloaded = await DownloadTracksForCombinationAsync(
                        httpClient, apiKey, targetPath, niche, mood);

                    downloadedCount += downloaded.Downloaded;
                    skippedCount += downloaded.Skipped;
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"  ERROR: {ex.Message}");
                    failedCount += TracksPerCombination;
                }

                // Small delay to avoid rate limiting
                await Task.Delay(500);
            }
        }

        Console.WriteLine();
        Console.WriteLine("=== Bootstrap Complete ===");
        Console.WriteLine($"Downloaded: {downloadedCount}");
        Console.WriteLine($"Skipped (already exists): {skippedCount}");
        Console.WriteLine($"Failed: {failedCount}");
    }

    /// <summary>
    /// Downloads tracks for a specific (niche, mood) combination.
    /// </summary>
    private static async Task<(int Downloaded, int Skipped)> DownloadTracksForCombinationAsync(
        HttpClient httpClient,
        string apiKey,
        string libraryPath,
        ContentNiche niche,
        MoodKeyword mood)
    {
        var searchQuery = NicheMusicProfiles.GetSearchKeywords(niche, mood);

        // Search Pixabay for tracks
        var tracks = await SearchPixabayMusicAsync(httpClient, apiKey, searchQuery);

        if (tracks.Count == 0)
        {
            Console.WriteLine($"  No tracks found for query: {searchQuery}");
            return (0, 0);
        }

        var nicheString = niche.ToString().ToLowerInvariant();
        var moodString = mood.ToString().ToLowerInvariant();

        int downloaded = 0;
        int skipped = 0;

        // Download up to TracksPerCombination tracks
        for (int i = 0; i < Math.Min(TracksPerCombination, tracks.Count); i++)
        {
            var track = tracks[i];
            var fileName = $"{nicheString}_{moodString}_{i + 1}.mp3";
            var filePath = Path.Combine(libraryPath, fileName);

            if (File.Exists(filePath))
            {
                Console.WriteLine($"  Skipping (exists): {fileName}");
                skipped++;
                continue;
            }

            try
            {
                Console.WriteLine($"  Downloading: {fileName} ({track.Title})");
                var audioData = await httpClient.GetByteArrayAsync(track.AudioUrl);
                await File.WriteAllBytesAsync(filePath, audioData);
                downloaded++;

                // Small delay between downloads
                await Task.Delay(200);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"  Failed to download {fileName}: {ex.Message}");
            }
        }

        return (downloaded, skipped);
    }

    /// <summary>
    /// Searches Pixabay Music API for tracks matching the query.
    /// </summary>
    private static async Task<List<PixabayTrack>> SearchPixabayMusicAsync(
        HttpClient httpClient,
        string apiKey,
        string query)
    {
        var requestUrl = $"{PixabayMusicEndpoint}?key={apiKey}&q={Uri.EscapeDataString(query)}&per_page={TracksPerCombination * 2}";

        try
        {
            var response = await httpClient.GetAsync(requestUrl);
            response.EnsureSuccessStatusCode();

            var jsonContent = await response.Content.ReadAsStringAsync();
            using var document = JsonDocument.Parse(jsonContent);

            var tracks = new List<PixabayTrack>();

            if (document.RootElement.TryGetProperty("hits", out var hitsArray))
            {
                foreach (var hit in hitsArray.EnumerateArray())
                {
                    var track = ParseTrackFromJson(hit);
                    if (track != null)
                    {
                        tracks.Add(track);
                    }
                }
            }

            return tracks;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"  Search failed: {ex.Message}");
            return [];
        }
    }

    /// <summary>
    /// Parses a track from the Pixabay JSON response.
    /// </summary>
    private static PixabayTrack? ParseTrackFromJson(JsonElement hit)
    {
        try
        {
            var id = hit.GetProperty("id").GetInt64();
            var title = hit.TryGetProperty("title", out var titleProp) ? titleProp.GetString() ?? "Unknown" : "Unknown";
            var duration = hit.TryGetProperty("duration", out var durationProp) ? durationProp.GetInt32() : 0;
            var audioUrl = hit.TryGetProperty("audio", out var audioProp) ? audioProp.GetString() ?? string.Empty : string.Empty;

            if (string.IsNullOrEmpty(audioUrl))
            {
                return null;
            }

            return new PixabayTrack(id, title, duration, audioUrl);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>
    /// Internal record for holding Pixabay track metadata.
    /// </summary>
    private sealed record PixabayTrack(long Id, string Title, int Duration, string AudioUrl);

    /// <summary>
    /// Entry point when running as a standalone script.
    /// Expects PIXABAY_API_KEY environment variable.
    /// </summary>
    public static async Task Main(string[] args)
    {
        var apiKey = Environment.GetEnvironmentVariable("PIXABAY_API_KEY");

        if (string.IsNullOrWhiteSpace(apiKey))
        {
            Console.WriteLine("Error: PIXABAY_API_KEY environment variable is not set.");
            Console.WriteLine("Please set the environment variable and try again.");
            Console.WriteLine("  Windows: set PIXABAY_API_KEY=your_api_key");
            Console.WriteLine("  Linux/Mac: export PIXABAY_API_KEY=your_api_key");
            Environment.Exit(1);
            return;
        }

        string? customPath = null;
        if (args.Length > 0)
        {
            customPath = args[0];
        }

        await RunAsync(apiKey, customPath);
    }
}
