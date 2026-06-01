using SharedLibrary.Enums;

namespace SharedLibrary.Models;

/// <summary>
/// Per-language data for one pipeline job: translated text, audio, video, and upload result.
/// </summary>
public class LanguageVariant
{
    public Guid     Id               { get; set; } = Guid.NewGuid();
    public Guid     JobId            { get; set; }
    public Language Language         { get; set; }

    // Translation
    public string   TranslatedTitle        { get; set; } = string.Empty;
    public string   TranslatedDescription  { get; set; } = string.Empty;
    public string   TranslatedNarration    { get; set; } = string.Empty;
    public List<string> TranslatedTags     { get; set; } = [];

    // Voice (ElevenLabs) // LAW-6-FALLBACK-OK
    public string?  AudioFilePath    { get; set; }
    public string?  AudioUrl         { get; set; }

    // Video (HeyGen / FFmpeg)
    public string?  VideoFilePath    { get; set; }
    public string?  VideoUrl         { get; set; }
    public string?  ThumbnailPath    { get; set; }
    
    /// <summary>
    /// The scene image variant (1 or 2) assigned to this language channel.
    /// Used for YouTube-safe distribution where different channels get different visual variants.
    /// </summary>
    public int?     AssignedVariant  { get; set; }

    // YouTube upload
    public string?  YouTubeVideoId   { get; set; }
    public string?  YouTubeUrl       => YouTubeVideoId is null
                                         ? null
                                         : $"https://www.youtube.com/watch?v={YouTubeVideoId}";

    // Status
    public LanguageVariantStatus Status { get; set; } = LanguageVariantStatus.Pending;
    public string?  ErrorMessage     { get; set; }
    public DateTime UpdatedAt        { get; set; } = DateTime.UtcNow;
}

public enum LanguageVariantStatus
{
    Pending, Translating, VoiceGenerating, VideoGenerating,
    ReadyForApproval, Approved, Rejected, Uploading, Uploaded, Failed
}
