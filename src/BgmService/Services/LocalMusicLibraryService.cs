using SharedLibrary.Intelligence.Bgm.V1;
using SharedLibrary.Models;

namespace BgmService.Services;

/// <summary>
/// Service for providing background music from a local pre-downloaded library.
/// Scans the local BGM library directory for files named "{niche}_{mood}_{index}.mp3".
/// Serves as a fallback when Pixabay service is unavailable.
/// </summary>
public class LocalMusicLibraryService : IBackgroundMusicService
{
    private readonly string _libraryPath;

    /// <summary>Default path for the local BGM library.</summary>
    private const string DefaultLibraryPath = @"C:\BharatPipeline\media\bgm\library";

    /// <summary>Average MP3 bitrate in KB/s (128kbps = 16KB/s) for duration estimation.</summary>
    private const double AverageMp3BitrateKbPerSecond = 16.0;

    public LocalMusicLibraryService(string? libraryPath = null)
    {
        _libraryPath = libraryPath ?? DefaultLibraryPath;
    }

    /// <summary>
    /// Fetches a background music track from the local library.
    /// Searches for files matching the pattern "{niche}_{mood}_{index}.mp3".
    /// Returns a random matching track if multiple are found.
    /// </summary>
    public Task<BGMTrack> GetBackgroundMusicAsync(BGMRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        // Ensure library directory exists
        if (!Directory.Exists(_libraryPath))
        {
            throw new DirectoryNotFoundException($"Local BGM library not found at: {_libraryPath}");
        }

        // Build search pattern: {niche}_{mood}_*.mp3
        var nicheString = request.Niche.ToString().ToLowerInvariant();
        var moodString = request.Mood.ToString().ToLowerInvariant();
        var searchPattern = $"{nicheString}_{moodString}_*.mp3";

        // Find matching files
        var matchingFiles = Directory.GetFiles(_libraryPath, searchPattern, SearchOption.TopDirectoryOnly);

        if (matchingFiles.Length == 0)
        {
            // Try broader search with just niche
            var nicheOnlyPattern = $"{nicheString}_*.mp3";
            matchingFiles = Directory.GetFiles(_libraryPath, nicheOnlyPattern, SearchOption.TopDirectoryOnly);
        }

        if (matchingFiles.Length == 0)
        {
            // Try any available file as last resort
            matchingFiles = Directory.GetFiles(_libraryPath, "*.mp3", SearchOption.TopDirectoryOnly);
        }

        if (matchingFiles.Length == 0)
        {
            throw new FileNotFoundException($"No BGM tracks found in local library for niche: {request.Niche}, mood: {request.Mood}");
        }

        // Phase V (Census V2 commit 213931a): deterministic selection.
        // Same (niche, mood, pool fingerprint) tuple always picks the same
        // file. Replayable. Track ID is a deterministic GUID derived from
        // the selected file path so a re-run of the same request emits
        // the same TrackId.
        var seedKey      = DeterministicBgmPicker.SeedKey(nicheString, moodString,
                                string.Join(";", matchingFiles.OrderBy(p => p, StringComparer.OrdinalIgnoreCase).Select(Path.GetFileName)));
        var selectedFile = DeterministicBgmPicker.Pick(matchingFiles, seedKey);
        var fileName     = Path.GetFileNameWithoutExtension(selectedFile);
        var trackId      = DeterministicGuid(selectedFile);

        // Parse file name to extract metadata: {niche}_{mood}_{index}
        var trackInfo = ParseTrackFileName(fileName);

        return Task.FromResult(new BGMTrack
        {
            TrackId = trackId,
            TrackName = fileName,
            AudioFilePath = selectedFile,
            AudioUrl = string.Empty, // Local file, no URL
            Duration = EstimateDuration(selectedFile),
            Mood = trackInfo.Mood ?? request.Mood,
            Source = "LocalLibrary",
            LicenseInfo = "Pre-downloaded royalty-free music",
            Tags = [trackInfo.Niche ?? nicheString, trackInfo.Mood?.ToString() ?? moodString, "local"]
        });
    }

    /// <summary>
    /// Phase V: deterministic GUID derived from the selected file path so a
    /// re-run of the same BGM request emits the same TrackId. Uses the
    /// first 16 bytes of Blake2b-256(path) — RFC-4122 variant bits not set
    /// because TrackId is an opaque identifier, not a routing or comparison
    /// key against external GUID systems.
    /// </summary>
    private static Guid DeterministicGuid(string path)
    {
        var digest = SharedLibrary.Intelligence.VideoLab.Blake2bHash.Hash(
            System.Text.Encoding.UTF8.GetBytes(path), digestBytes: 16).Digest;
        return new Guid(digest);
    }

    /// <summary>
    /// Parses the track file name to extract niche, mood, and index.
    /// Expected format: "{niche}_{mood}_{index}"
    /// </summary>
    private static (string? Niche, MoodKeyword? Mood, int? Index) ParseTrackFileName(string fileName)
    {
        var parts = fileName.Split('_');

        if (parts.Length < 3)
        {
            return (null, null, null);
        }

        string? niche = parts[0];
        MoodKeyword? mood = null;
        int? index = null;

        // Try to parse mood
        if (Enum.TryParse<MoodKeyword>(parts[1], ignoreCase: true, out var parsedMood))
        {
            mood = parsedMood;
        }

        // Try to parse index
        if (int.TryParse(parts[2], out var parsedIndex))
        {
            index = parsedIndex;
        }

        return (niche, mood, index);
    }

    /// <summary>
    /// Estimates the duration of an MP3 file based on file size.
    /// Uses average bitrate assumption of 128kbps.
    /// Returns a default estimate if unable to read file metadata.
    /// </summary>
    private static double EstimateDuration(string filePath)
    {
        try
        {
            // Estimate based on file size (average MP3 bitrate ~128kbps = 16KB/s)
            var fileInfo = new FileInfo(filePath);
            var fileSizeKb = fileInfo.Length / 1024.0;
            return fileSizeKb / AverageMp3BitrateKbPerSecond;
        }
        catch
        {
            // Default to 120 seconds if unable to estimate
            return 120.0;
        }
    }

    /// <summary>
    /// Gets a list of all available tracks in the local library.
    /// </summary>
    public IReadOnlyList<string> GetAvailableTracks()
    {
        if (!Directory.Exists(_libraryPath))
        {
            return Array.Empty<string>();
        }

        return Directory.GetFiles(_libraryPath, "*.mp3", SearchOption.TopDirectoryOnly)
            .Select(Path.GetFileNameWithoutExtension)
            .Where(name => name != null)
            .Cast<string>()
            .ToList();
    }

    /// <summary>
    /// Checks if the local library has any tracks for the specified niche and mood.
    /// </summary>
    public bool HasTracksForNicheAndMood(ContentNiche niche, MoodKeyword mood)
    {
        if (!Directory.Exists(_libraryPath))
        {
            return false;
        }

        var nicheString = niche.ToString().ToLowerInvariant();
        var moodString = mood.ToString().ToLowerInvariant();
        var searchPattern = $"{nicheString}_{moodString}_*.mp3";

        return Directory.GetFiles(_libraryPath, searchPattern, SearchOption.TopDirectoryOnly).Length > 0;
    }
}
