using SharedLibrary.Enums;

namespace SharedLibrary.DTOs;

public class JobStatusResponse
{
    public Guid      JobId    { get; set; }
    public string    Topic    { get; set; } = string.Empty;
    public Niche     Niche    { get; set; }
    public JobStatus Status   { get; set; }
    public string?   Error    { get; set; }
    public DateTime  Created  { get; set; }
    public DateTime  Updated  { get; set; }
    public Language? PrimaryLanguage { get; set; }

    public List<VariantStatus> Variants { get; set; } = [];
}

public class VariantStatus
{
    public Language Language       { get; set; }
    public string   StatusName     { get; set; } = string.Empty;
    public string?  YouTubeUrl     { get; set; }
    public string?  VideoFilePath  { get; set; }
    public string?  Error          { get; set; }
    
    // Individual stage statuses for the new pipeline model
    public StageStatus? ScriptStatus      { get; set; }
    public StageStatus? TranslationStatus { get; set; }
    public StageStatus? VoiceStatus       { get; set; }
    public StageStatus? VideoStatus       { get; set; }
    public StageStatus? ReviewStatus      { get; set; }
    public StageStatus? UploadStatus      { get; set; }
}
