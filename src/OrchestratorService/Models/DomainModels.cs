namespace OrchestratorService.Models;

/// <summary>
/// Background music track in the library.
/// </summary>
// Moved to SharedLibrary.Models.OrchestratorModels.cs
// public class MusicTrack
// {
//     public Guid Id { get; set; } = Guid.NewGuid();
//     public string Name { get; set; } = string.Empty;
//     public string? Artist { get; set; }
//     public int Duration { get; set; } // Duration in seconds
//     public string FilePath { get; set; } = string.Empty;
//     public string? FileUrl { get; set; }
//     
//     // Categorization
//     public string Mood { get; set; } = "Neutral";
//     public string Genre { get; set; } = "Instrumental";
//     public string? CompatibleNiches { get; set; } // Comma-separated niche IDs
//     
//     // Metadata
//     public int? BPM { get; set; }
//     public bool IsActive { get; set; } = true;
//     public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
// }

/// <summary>
/// Reusable character reference for consistent visual generation.
/// </summary>
public class Character
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? ReferenceImageUrl { get; set; }
    public string? LocalFilePath { get; set; }
    
    // Character traits for consistent generation
    public string? VisualDescription { get; set; }
    public string? Tags { get; set; } // Comma-separated tags
    
    // Usage tracking
    public int UsageCount { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// Activity log entry for audit trail.
/// </summary>
public class ActivityLog
{
    public long Id { get; set; }
    public Guid? JobId { get; set; }
    public string ActivityType { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string? Metadata { get; set; } // JSON
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// Cached dashboard statistics.
/// </summary>
public class DashboardStats
{
    public int Id { get; set; } = 1;
    public int TotalJobs { get; set; }
    public int PendingJobs { get; set; }
    public int ActiveJobs { get; set; }
    public int CompletedJobs { get; set; }
    public int FailedJobs { get; set; }
    public int AwaitingApproval { get; set; }
    public int TotalVideosPublished { get; set; }
    public decimal SuccessRate { get; set; }
    public DateTime LastCalculatedAt { get; set; } = DateTime.UtcNow;
    
    // Weekly activity (JSON arrays for charts)
    public string? WeeklyScriptsCreated { get; set; }
    public string? WeeklyVideosPublished { get; set; }
    
    // Language breakdown
    public string? VideosByLanguage { get; set; }
}

/// <summary>
/// Activity types for logging.
/// </summary>
public static class ActivityTypes
{
    public const string JobCreated = "JobCreated";
    public const string ScriptGenerated = "ScriptGenerated";
    public const string TranslationStarted = "TranslationStarted";
    public const string TranslationCompleted = "TranslationCompleted";
    public const string VoiceGenerated = "VoiceGenerated";
    public const string VideoGenerated = "VideoGenerated";
    public const string JobApproved = "JobApproved";
    public const string JobRejected = "JobRejected";
    public const string UploadStarted = "UploadStarted";
    public const string UploadCompleted = "UploadCompleted";
    public const string JobCompleted = "JobCompleted";
    public const string JobFailed = "JobFailed";
}
