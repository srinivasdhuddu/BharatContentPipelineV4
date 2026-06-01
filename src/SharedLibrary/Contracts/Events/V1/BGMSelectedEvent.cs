namespace SharedLibrary.Events;

/// <summary>
/// Event raised when background music has been selected for the video.
/// Contains the selected BGM track information.
/// </summary>
public record BGMSelectedEvent
{
    /// <summary>Pipeline job ID this event belongs to.</summary>
    public Guid JobId { get; init; }
    
    /// <summary>Unique identifier of the selected BGM track.</summary>
    public required string TrackId { get; init; }
    
    /// <summary>Display name of the BGM track.</summary>
    public string TrackName { get; init; } = string.Empty;
    
    /// <summary>URL to access/download the BGM track.</summary>
    public required string TrackUrl { get; init; }
    
    /// <summary>Duration of the BGM track in seconds.</summary>
    public double DurationSeconds { get; init; }
    
    /// <summary>Genre or mood category of the BGM.</summary>
    public string? Genre { get; init; }
    
    /// <summary>Timestamp when the BGM was selected.</summary>
    public DateTime SelectedAt { get; init; } = DateTime.UtcNow;
}
