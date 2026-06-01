using SharedLibrary.Enums;

namespace YouTubeService.Models;

/// <summary>
/// Response showing the scheduled publish times for all languages in a job.
/// </summary>
public class UploadScheduleResponse
{
    /// <summary>Pipeline job ID.</summary>
    public Guid JobId { get; set; }

    /// <summary>Base time from which offsets are calculated.</summary>
    public DateTime BaseTime { get; set; }

    /// <summary>Scheduled publish times for each language.</summary>
    public List<LanguageScheduleEntry> Schedule { get; set; } = [];
}

/// <summary>
/// Individual schedule entry for a language.
/// </summary>
public class LanguageScheduleEntry
{
    /// <summary>Language enum value.</summary>
    public Language Language { get; set; }

    /// <summary>ISO language code (e.g., "en", "hi", "te").</summary>
    public string LanguageCode { get; set; } = string.Empty;

    /// <summary>Human-readable language name.</summary>
    public string LanguageName { get; set; } = string.Empty;

    /// <summary>Hour offset from base time.</summary>
    public int HourOffset { get; set; }

    /// <summary>Scheduled publish time in UTC (ISO 8601).</summary>
    public DateTime ScheduledPublishTimeUtc { get; set; }

    /// <summary>Scheduled publish time in ISO 8601 format for YouTube API.</summary>
    public string ScheduledPublishTimeIso8601 => ScheduledPublishTimeUtc.ToString("O");

    /// <summary>Human-readable countdown from now.</summary>
    public string CountdownFromNow => FormatCountdown(ScheduledPublishTimeUtc - DateTime.UtcNow);

    private static string FormatCountdown(TimeSpan span)
    {
        if (span.TotalSeconds < 0)
            return "Already published";

        if (span.TotalHours < 1)
            return $"{(int)span.TotalMinutes} minutes";

        if (span.TotalDays < 1)
            return $"{(int)span.TotalHours}h {span.Minutes}m";

        return $"{(int)span.TotalDays}d {span.Hours}h";
    }
}

/// <summary>
/// Response showing upload status for all languages in a job.
/// </summary>
public class UploadStatusResponse
{
    /// <summary>Pipeline job ID.</summary>
    public Guid JobId { get; set; }

    /// <summary>Overall job status.</summary>
    public string JobStatus { get; set; } = string.Empty;

    /// <summary>Total number of languages.</summary>
    public int TotalLanguages { get; set; }

    /// <summary>Number of successful uploads.</summary>
    public int UploadedCount { get; set; }

    /// <summary>Number of pending uploads.</summary>
    public int PendingCount { get; set; }

    /// <summary>Number of failed uploads.</summary>
    public int FailedCount { get; set; }

    /// <summary>Status for each language.</summary>
    public List<LanguageUploadStatusEntry> Languages { get; set; } = [];
}

/// <summary>
/// Individual upload status entry for a language.
/// </summary>
public class LanguageUploadStatusEntry
{
    /// <summary>Language enum value.</summary>
    public Language Language { get; set; }

    /// <summary>ISO language code.</summary>
    public string LanguageCode { get; set; } = string.Empty;

    /// <summary>Current status.</summary>
    public string Status { get; set; } = string.Empty;

    /// <summary>YouTube video ID if uploaded.</summary>
    public string? VideoId { get; set; }

    /// <summary>YouTube video URL if uploaded.</summary>
    public string? VideoUrl { get; set; }

    /// <summary>Scheduled publish time if set.</summary>
    public DateTime? ScheduledPublishTime { get; set; }

    /// <summary>Error message if failed.</summary>
    public string? ErrorMessage { get; set; }
}
