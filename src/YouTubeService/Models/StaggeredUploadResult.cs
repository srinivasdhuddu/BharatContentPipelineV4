using SharedLibrary.Enums;

namespace YouTubeService.Models;

/// <summary>
/// Result of a staggered upload operation for all language variants.
/// </summary>
public class StaggeredUploadResult
{
    /// <summary>Pipeline job ID these uploads belong to.</summary>
    public Guid JobId { get; set; }

    /// <summary>Base time from which all offsets are calculated.</summary>
    public DateTime BaseTime { get; set; }

    /// <summary>Results for each language upload.</summary>
    public List<LanguageUploadResult> LanguageResults { get; set; } = [];

    /// <summary>Total number of successful uploads.</summary>
    public int SuccessCount => LanguageResults.Count(r => r.Success);

    /// <summary>Total number of failed uploads.</summary>
    public int FailureCount => LanguageResults.Count(r => !r.Success);

    /// <summary>Whether all uploads succeeded.</summary>
    public bool AllSucceeded => LanguageResults.All(r => r.Success);
}

/// <summary>
/// Result of an individual language upload within a staggered upload operation.
/// </summary>
public class LanguageUploadResult
{
    /// <summary>Language for this upload.</summary>
    public Language Language { get; set; }

    /// <summary>ISO language code (e.g., "en", "hi", "te").</summary>
    public string LanguageCode { get; set; } = string.Empty;

    /// <summary>Whether the upload succeeded.</summary>
    public bool Success { get; set; }

    /// <summary>YouTube video ID if successful.</summary>
    public string? VideoId { get; set; }

    /// <summary>YouTube video URL if successful.</summary>
    public string? VideoUrl { get; set; }

    /// <summary>Scheduled publish time (ISO 8601) for this video.</summary>
    public DateTime? ScheduledPublishTime { get; set; }

    /// <summary>Hour offset from base time (before jitter).</summary>
    public int HourOffset { get; set; }

    /// <summary>Actual jitter applied in minutes (+/- 30 min range).</summary>
    public int JitterMinutes { get; set; }

    /// <summary>Error message if upload failed.</summary>
    public string? ErrorMessage { get; set; }

    /// <summary>Timestamp when upload completed.</summary>
    public DateTime UploadedAt { get; set; }
}
