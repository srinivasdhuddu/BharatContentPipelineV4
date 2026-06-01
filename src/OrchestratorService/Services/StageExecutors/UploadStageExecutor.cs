using Microsoft.EntityFrameworkCore;
using OrchestratorService.Data;
using SharedLibrary.Enums;
using SharedLibrary.Interfaces;
using SharedLibrary.Models.Database;

namespace OrchestratorService.Services.StageExecutors;

/// <summary>
/// Upload stage executor - uploads content to YouTube.
/// Only executes after explicit approval.
/// </summary>
public class UploadStageExecutor : BaseStageExecutor
{
    private readonly PipelineDbContext _db;
    private readonly PipelineHttpClients _httpClients;
    private readonly IVersioningService _versioningService;

    public UploadStageExecutor(
        PipelineDbContext db,
        PipelineHttpClients httpClients,
        IVersioningService versioningService,
        ILogger<UploadStageExecutor> logger) : base(logger)
    {
        _db = db;
        _httpClients = httpClients;
        _versioningService = versioningService;
    }

    public override PipelineStage Stage => PipelineStage.Upload;
    
    /// <summary>
    /// Upload requires explicit human approval.
    /// This is the final gate before publishing.
    /// </summary>
    public override bool RequiresApproval => true;

    public override async Task<bool> ValidatePrerequisitesAsync(Guid languageJobId, CancellationToken ct = default)
    {
        var languageJob = await _db.LanguageJobs
            .FirstOrDefaultAsync(lj => lj.Id == languageJobId, ct);

        if (languageJob == null)
            return false;

        // Upload requires:
        // 1. Review to be complete
        // 2. Explicit approval for upload
        return languageJob.ReviewStatus == StageStatus.Completed &&
               languageJob.IsApprovedForUpload;
    }

    public override async Task<StageExecutionResult> ExecuteAsync(StageExecutionContext context, CancellationToken ct = default)
    {
        Logger.LogInformation("Executing YouTube upload. LanguageJobId={LanguageJobId}, Language={Language}", 
            context.LanguageJobId, context.Language);

        try
        {
            // Verify approval
            var languageJob = await _db.LanguageJobs
                .FirstOrDefaultAsync(lj => lj.Id == context.LanguageJobId, ct)
                ?? throw new InvalidOperationException($"Language job {context.LanguageJobId} not found");

            if (!languageJob.IsApprovedForUpload)
            {
                Logger.LogWarning("Upload not approved. LanguageJobId={LanguageJobId}", context.LanguageJobId);
                return StageExecutionResult.AwaitingEdit();
            }

            // Get the output
            var output = await _db.LanguageJobOutputs
                .FirstOrDefaultAsync(o => o.LanguageJobId == context.LanguageJobId && o.IsActive, ct)
                ?? throw new InvalidOperationException($"No output found for language job {context.LanguageJobId}");

            if (string.IsNullOrEmpty(output.VideoFilePath))
            {
                return StageExecutionResult.Failed("NO_VIDEO", "Video file not available for upload");
            }

            // Get metadata for upload
            string title, description;
            List<string> tags;

            if (context.IsPrimaryLanguage)
            {
                var script = await _versioningService.GetActiveScriptVersionAsync(context.JobId, ct)
                    ?? throw new InvalidOperationException($"No script found for job {context.JobId}");
                title = script.Title;
                description = script.Description;
                tags = script.Tags.Split(',', StringSplitOptions.RemoveEmptyEntries).ToList();
            }
            else
            {
                var translation = await _versioningService.GetActiveTranslationVersionAsync(context.LanguageJobId, ct)
                    ?? throw new InvalidOperationException($"No translation found for language job {context.LanguageJobId}");
                title = translation.TranslatedTitle;
                description = translation.TranslatedDescription;
                tags = translation.TranslatedTags.Split(',', StringSplitOptions.RemoveEmptyEntries).ToList();
            }

            // P1.8 NOTE: The real Cinema OS does NOT push to YouTube from here.
            // This UploadStageExecutor is part of the legacy/aspirational
            // ContentService pipeline. The pre-publish moderation gate runs in
            // the real OneVideo publication path (see SharedLibrary.Moderation
            // .IContentModerationGate + OneVideoPublicationComposer pre-bundle
            // documentation). YouTube interaction in real Cinema OS is
            // read-only monitoring (IYouTubeVideoMonitor) of already-published
            // URLs for views / content-policy strikes — not upload.

            // Call YouTube Service
            var uploadResult = await _httpClients.UploadToYouTubeAsync(
                context.LanguageJobId,
                output.VideoFilePath,
                title,
                description,
                tags,
                context.Language,
                ct);

            if (uploadResult == null || string.IsNullOrEmpty(uploadResult.VideoId))
            {
                return StageExecutionResult.Failed("UPLOAD_FAILED", "YouTube upload returned no video ID");
            }

            // Update language job with YouTube info
            languageJob.YouTubeVideoId = uploadResult.VideoId;
            languageJob.YouTubeUrl = uploadResult.VideoUrl;
            languageJob.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);

            Logger.LogInformation("Upload completed. LanguageJobId={LanguageJobId}, YouTubeId={YouTubeId}, Url={Url}", 
                context.LanguageJobId, uploadResult.VideoId, uploadResult.VideoUrl);

            return StageExecutionResult.Succeeded(uploadResult.CostUsd, new Dictionary<string, object>
            {
                { "YouTubeVideoId", uploadResult.VideoId },
                { "YouTubeUrl", uploadResult.VideoUrl ?? "" }
            });
        }
        catch (HttpRequestException ex)
        {
            var errorCode = GetErrorCode(ex);
            Logger.LogError(ex, "YouTube upload HTTP error. LanguageJobId={LanguageJobId}, ErrorCode={ErrorCode}", 
                context.LanguageJobId, errorCode);
            
            // YouTube uploads can have quota issues
            if (errorCode == "429")
            {
                return StageExecutionResult.Failed("YOUTUBE_QUOTA", 
                    "YouTube daily upload quota exceeded. Will retry tomorrow.", true, 86400); // 24 hour retry
            }
            
            return StageExecutionResult.Failed(errorCode, ex.Message, errorCode != "UNAUTHORIZED" && errorCode != "FORBIDDEN");
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "YouTube upload failed. LanguageJobId={LanguageJobId}", context.LanguageJobId);
            return StageExecutionResult.Failed("EXCEPTION", ex.Message);
        }
    }
}

/// <summary>
/// Result from YouTube upload service.
/// </summary>
public class YouTubeUploadResult
{
    public string VideoId { get; set; } = string.Empty;
    public string? VideoUrl { get; set; }
    public string? ChannelId { get; set; }
    public decimal? CostUsd { get; set; }
}
