namespace BgmService.Models;

/// <summary>
/// Represents a background music track with metadata.
/// </summary>
public class BGMTrack
{
    /// <summary>Unique identifier for the track.</summary>
    public Guid TrackId { get; set; }

    /// <summary>Human-readable name of the track.</summary>
    public string TrackName { get; set; } = string.Empty;

    /// <summary>Local file path where the audio file is stored.</summary>
    public string AudioFilePath { get; set; } = string.Empty;

    /// <summary>URL to access the audio file remotely.</summary>
    public string AudioUrl { get; set; } = string.Empty;

    /// <summary>Duration of the track in seconds.</summary>
    public double Duration { get; set; }

    /// <summary>Mood keyword associated with the track.</summary>
    public MoodKeyword Mood { get; set; }

    /// <summary>Source of the track (e.g., "Pixabay", "Generated", "Custom").</summary>
    public string Source { get; set; } = string.Empty;

    /// <summary>License information for the track.</summary>
    public string LicenseInfo { get; set; } = string.Empty;

    /// <summary>Tags for categorization and search (e.g., "calm", "traditional", "instrumental").</summary>
    public List<string> Tags { get; set; } = [];
}
