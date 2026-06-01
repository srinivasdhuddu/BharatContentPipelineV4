namespace SharedLibrary.Models.Database;

/// <summary>
/// Outputs entity - stores generated outputs per language.
/// Supports versioning - new outputs create new records.
/// </summary>
public class LanguageJobOutputEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid LanguageJobId { get; set; }
    
    // ══════════════════════════════════════════════════════════════════════════
    // VERSION INFO
    // ══════════════════════════════════════════════════════════════════════════
    
    /// <summary>Output version number</summary>
    public int VersionNumber { get; set; } = 1;
    
    /// <summary>Whether this is the active version</summary>
    public bool IsActive { get; set; } = true;
    
    // ══════════════════════════════════════════════════════════════════════════
    // METADATA
    // ══════════════════════════════════════════════════════════════════════════
    
    /// <summary>Final title for YouTube</summary>
    public string Title { get; set; } = string.Empty;
    
    /// <summary>Final description for YouTube</summary>
    public string Description { get; set; } = string.Empty;
    
    /// <summary>Final tags for YouTube (comma-separated)</summary>
    public string Tags { get; set; } = string.Empty;
    
    /// <summary>Category ID for YouTube</summary>
    public string? YouTubeCategoryId { get; set; }
    
    /// <summary>Privacy status for YouTube</summary>
    public string? PrivacyStatus { get; set; }
    
    // ══════════════════════════════════════════════════════════════════════════
    // VOICE OUTPUT
    // ══════════════════════════════════════════════════════════════════════════
    
    /// <summary>Voice audio file path (local)</summary>
    public string? VoiceFilePath { get; set; }
    
    /// <summary>Voice audio URL (CDN/storage)</summary>
    public string? VoiceUrl { get; set; }
    
    /// <summary>Voice duration in seconds</summary>
    public double? VoiceDurationSeconds { get; set; }
    
    /// <summary>Voice ID used (ElevenLabs)</summary> // LAW-6-FALLBACK-OK
    public string? VoiceId { get; set; }
    
    /// <summary>Voice file size in bytes</summary>
    public long? VoiceFileSizeBytes { get; set; }
    
    /// <summary>Voice emotion setting used</summary>
    public string? VoiceEmotion { get; set; }
    
    /// <summary>Voice speed setting used</summary>
    public float? VoiceSpeed { get; set; }
    
    // ══════════════════════════════════════════════════════════════════════════
    // VIDEO OUTPUT
    // ══════════════════════════════════════════════════════════════════════════
    
    /// <summary>Video file path (local)</summary>
    public string? VideoFilePath { get; set; }
    
    /// <summary>Video URL (CDN/storage)</summary>
    public string? VideoUrl { get; set; }
    
    /// <summary>Video duration in seconds</summary>
    public double? VideoDurationSeconds { get; set; }
    
    /// <summary>Video resolution (e.g., "1920x1080")</summary>
    public string? VideoResolution { get; set; }
    
    /// <summary>Video file size in bytes</summary>
    public long? VideoFileSizeBytes { get; set; }
    
    // ══════════════════════════════════════════════════════════════════════════
    // THUMBNAIL OUTPUT
    // ══════════════════════════════════════════════════════════════════════════
    
    /// <summary>Thumbnail file path (local)</summary>
    public string? ThumbnailFilePath { get; set; }
    
    /// <summary>Thumbnail URL (CDN/storage)</summary>
    public string? ThumbnailUrl { get; set; }
    
    /// <summary>Thumbnail text overlay used</summary>
    public string? ThumbnailText { get; set; }
    
    // ══════════════════════════════════════════════════════════════════════════
    // AVAILABILITY FLAGS
    // ══════════════════════════════════════════════════════════════════════════
    
    public bool HasTitle { get; set; }
    public bool HasDescription { get; set; }
    public bool HasNarration { get; set; }
    public bool HasTags { get; set; }
    public bool HasVoiceAudio { get; set; }
    public bool HasVideo { get; set; }
    public bool HasThumbnail { get; set; }
    
    // ══════════════════════════════════════════════════════════════════════════
    // TIMESTAMPS
    // ══════════════════════════════════════════════════════════════════════════
    
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    
    // ══════════════════════════════════════════════════════════════════════════
    // NAVIGATION
    // ══════════════════════════════════════════════════════════════════════════
    
    public LanguageJobEntity? LanguageJob { get; set; }
}
