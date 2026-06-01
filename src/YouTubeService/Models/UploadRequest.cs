namespace YouTubeService.Models;

/// <summary>
/// Request model for uploading a video to YouTube.
/// </summary>
public class UploadRequest
{
    /// <summary>Path to the video file to upload.</summary>
    public string VideoFilePath { get; set; } = string.Empty;

    /// <summary>Path to the thumbnail image file.</summary>
    public string ThumbnailFilePath { get; set; } = string.Empty;

    /// <summary>Video title.</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>Video description.</summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>Tags/keywords for the video.</summary>
    public List<string> Tags { get; set; } = [];

    /// <summary>Human-readable language name (e.g., "Hindi", "Telugu").</summary>
    public string Language { get; set; } = string.Empty;

    /// <summary>Language code (e.g., "hi", "te", "en").</summary>
    public string LanguageCode { get; set; } = string.Empty;

    /// <summary>YouTube category ID (default: "27" for Education).</summary>
    public string CategoryId { get; set; } = "27";

    /// <summary>Privacy status of the video (default: "private").</summary>
    public string PrivacyStatus { get; set; } = "private";

    /// <summary>Associated pipeline job identifier.</summary>
    public Guid JobId { get; set; }

    /// <summary>AI disclosure label indicating AI-generated content (always true).</summary>
    public bool AIDisclosureLabel { get; set; } = true;

    /// <summary>Scheduled publish time for the video (optional).</summary>
    public DateTime? ScheduledPublishTime { get; set; }
}
