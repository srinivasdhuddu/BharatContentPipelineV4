namespace YouTubeService.Models;

/// <summary>
/// Result model for a completed YouTube video upload.
/// </summary>
public class UploadResult
{
    /// <summary>YouTube video ID.</summary>
    public string VideoId { get; set; } = string.Empty;

    /// <summary>Full URL to the uploaded video.</summary>
    public string VideoUrl { get; set; } = string.Empty;

    /// <summary>YouTube channel ID where the video was uploaded.</summary>
    public string ChannelId { get; set; } = string.Empty;

    /// <summary>Human-readable language name (e.g., "Hindi", "Telugu").</summary>
    public string Language { get; set; } = string.Empty;

    /// <summary>Timestamp when the video was uploaded.</summary>
    public DateTime UploadedAt { get; set; }

    /// <summary>Upload status (e.g., "uploaded", "processing", "failed").</summary>
    public string Status { get; set; } = string.Empty;
}
