using SharedLibrary.Enums;

namespace SharedLibrary.Models;

/// <summary>
/// Complete per-language pipeline job with full stage tracking, versioning, and review.
/// This is the enhanced model for the new UI requirements.
/// </summary>
public class LanguageJob
{
    public Guid Id { get; set; } = Guid.NewGuid();
    
    /// <summary>Parent job ID.</summary>
    public Guid JobId { get; set; }
    
    /// <summary>Language for this pipeline.</summary>
    public Language Language { get; set; }
    
    /// <summary>Language code (e.g., "hi", "en", "te").</summary>
    public string LanguageCode => Language.ToString().ToLowerInvariant();
    
    // ═══════════════════════════════════════════════════════════════════════════
    // STAGE TRACKING
    // ═══════════════════════════════════════════════════════════════════════════
    
    /// <summary>Script stage status.</summary>
    public StageInfo ScriptStage { get; set; } = new() { Stage = PipelineStage.Script };
    
    /// <summary>Translation stage status.</summary>
    public StageInfo TranslationStage { get; set; } = new() { Stage = PipelineStage.Translation };
    
    /// <summary>Voice generation stage status.</summary>
    public StageInfo VoiceStage { get; set; } = new() { Stage = PipelineStage.Voice };
    
    /// <summary>Video generation stage status.</summary>
    public StageInfo VideoStage { get; set; } = new() { Stage = PipelineStage.Video };
    
    /// <summary>AI review stage status.</summary>
    public StageInfo ReviewStage { get; set; } = new() { Stage = PipelineStage.Review };
    
    /// <summary>Upload stage status.</summary>
    public StageInfo UploadStage { get; set; } = new() { Stage = PipelineStage.Upload };
    
    /// <summary>Get all stages for iteration.</summary>
    public IEnumerable<StageInfo> AllStages => new[] 
    { 
        ScriptStage, TranslationStage, VoiceStage, 
        VideoStage, ReviewStage, UploadStage 
    };
    
    /// <summary>Get current active stage.</summary>
    public StageInfo? CurrentStage => AllStages
        .FirstOrDefault(s => s.Status == StageStatus.Processing || s.Status == StageStatus.Retrying)
        ?? AllStages.FirstOrDefault(s => s.Status == StageStatus.Pending);
    
    /// <summary>Get stage by type.</summary>
    public StageInfo GetStage(PipelineStage stage) => stage switch
    {
        PipelineStage.Script => ScriptStage,
        PipelineStage.Translation => TranslationStage,
        PipelineStage.Voice => VoiceStage,
        PipelineStage.Video => VideoStage,
        PipelineStage.Review => ReviewStage,
        PipelineStage.Upload => UploadStage,
        _ => throw new ArgumentOutOfRangeException(nameof(stage))
    };
    
    // ═══════════════════════════════════════════════════════════════════════════
    // CONTENT OUTPUTS
    // ═══════════════════════════════════════════════════════════════════════════
    
    /// <summary>Translated or original title.</summary>
    public string Title { get; set; } = string.Empty;
    
    /// <summary>Translated or original description.</summary>
    public string Description { get; set; } = string.Empty;
    
    /// <summary>Translated or original narration text.</summary>
    public string NarrationText { get; set; } = string.Empty;
    
    /// <summary>Translated or original tags.</summary>
    public List<string> Tags { get; set; } = [];
    
    /// <summary>Thumbnail text overlay.</summary>
    public string ThumbnailText { get; set; } = string.Empty;
    
    // ═══════════════════════════════════════════════════════════════════════════
    // GENERATED ARTIFACTS
    // ═══════════════════════════════════════════════════════════════════════════
    
    /// <summary>Voice audio file URL.</summary>
    public string? VoiceAudioUrl { get; set; }
    
    /// <summary>Voice audio local file path.</summary>
    public string? VoiceAudioPath { get; set; }
    
    /// <summary>Voice audio duration in seconds.</summary>
    public double? VoiceAudioDurationSec { get; set; }
    
    /// <summary>Generated video URL.</summary>
    public string? VideoUrl { get; set; }
    
    /// <summary>Generated video local file path.</summary>
    public string? VideoPath { get; set; }
    
    /// <summary>Video duration in seconds.</summary>
    public double? VideoDurationSec { get; set; }
    
    /// <summary>Thumbnail image URL.</summary>
    public string? ThumbnailUrl { get; set; }
    
    /// <summary>Thumbnail local file path.</summary>
    public string? ThumbnailPath { get; set; }
    
    // ═══════════════════════════════════════════════════════════════════════════
    // YOUTUBE UPLOAD
    // ═══════════════════════════════════════════════════════════════════════════
    
    /// <summary>YouTube video ID after upload.</summary>
    public string? YouTubeVideoId { get; set; }
    
    /// <summary>YouTube video URL.</summary>
    public string? YouTubeUrl => YouTubeVideoId is null 
        ? null 
        : $"https://www.youtube.com/watch?v={YouTubeVideoId}";
    
    /// <summary>Whether to auto-upload when approved.</summary>
    public bool AutoUpload { get; set; } = true;
    
    // ═══════════════════════════════════════════════════════════════════════════
    // REVIEW & APPROVAL
    // ═══════════════════════════════════════════════════════════════════════════
    
    /// <summary>AI policy review report.</summary>
    public ReviewReport? ReviewReport { get; set; }
    
    /// <summary>Whether content has been approved for upload.</summary>
    public bool IsApproved { get; set; }
    
    /// <summary>Approval timestamp.</summary>
    public DateTime? ApprovedAt { get; set; }
    
    /// <summary>Who approved the content.</summary>
    public string? ApprovedBy { get; set; }
    
    // ═══════════════════════════════════════════════════════════════════════════
    // VERSIONING & HISTORY
    // ═══════════════════════════════════════════════════════════════════════════
    
    /// <summary>Content version history.</summary>
    public List<ContentVersion> Versions { get; set; } = [];
    
    /// <summary>Current version number.</summary>
    public int CurrentVersion => Versions.Count > 0 
        ? Versions.Max(v => v.VersionNumber) 
        : 1;
    
    /// <summary>Human actions performed on this language job.</summary>
    public List<HumanAction> HumanActions { get; set; } = [];
    
    /// <summary>Count of human interventions.</summary>
    public int HumanActionCount => HumanActions.Count;
    
    // ═══════════════════════════════════════════════════════════════════════════
    // COST TRACKING
    // ═══════════════════════════════════════════════════════════════════════════
    
    /// <summary>Estimated translation cost in USD.</summary>
    public decimal EstimatedTranslationCostUsd { get; set; }
    
    /// <summary>Estimated voice generation cost in USD.</summary>
    public decimal EstimatedVoiceCostUsd { get; set; }
    
    /// <summary>Estimated video generation cost in USD.</summary>
    public decimal EstimatedVideoCostUsd { get; set; }
    
    /// <summary>Total estimated cost in USD.</summary>
    public decimal TotalEstimatedCostUsd => 
        EstimatedTranslationCostUsd + EstimatedVoiceCostUsd + EstimatedVideoCostUsd;
    
    /// <summary>Actual total cost incurred in USD.</summary>
    public decimal ActualCostUsd { get; set; }
    
    // ═══════════════════════════════════════════════════════════════════════════
    // TIMESTAMPS
    // ═══════════════════════════════════════════════════════════════════════════
    
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    
    // ═══════════════════════════════════════════════════════════════════════════
    // COMPUTED PROPERTIES
    // ═══════════════════════════════════════════════════════════════════════════
    
    /// <summary>Overall progress percentage (0-100).</summary>
    public int ProgressPercent
    {
        get
        {
            var stages = AllStages.ToList();
            var completed = stages.Count(s => s.Status == StageStatus.Completed || s.Status == StageStatus.Skipped);
            return (int)((completed / (double)stages.Count) * 100);
        }
    }
    
    /// <summary>Whether this language job has any failures.</summary>
    public bool HasFailures => AllStages.Any(s => s.Status == StageStatus.Failed);
    
    /// <summary>Whether this language job is fully complete.</summary>
    public bool IsComplete => AllStages.All(s => s.IsTerminal);
    
    /// <summary>Whether this language job is currently processing.</summary>
    public bool IsProcessing => AllStages.Any(s => 
        s.Status == StageStatus.Processing || s.Status == StageStatus.Retrying);
    
    /// <summary>Total retry count across all stages.</summary>
    public int TotalRetryCount => AllStages.Sum(s => s.RetryCount);
    
    /// <summary>Get overall status text for display.</summary>
    public string StatusText
    {
        get
        {
            if (UploadStage.Status == StageStatus.Completed) return "Uploaded";
            if (HasFailures) return "Failed";
            if (IsProcessing) return $"Processing: {CurrentStage?.Stage}";
            if (ReviewStage.Status == StageStatus.Completed && !IsApproved) return "Awaiting Approval";
            return CurrentStage?.Stage.ToString() ?? "Pending";
        }
    }
}
