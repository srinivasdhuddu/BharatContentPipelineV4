using Microsoft.EntityFrameworkCore;
using OrchestratorService.Data;
using SharedLibrary.Enums;
using SharedLibrary.Interfaces;
using SharedLibrary.Models.Database;

namespace OrchestratorService.Services.StageExecutors;

/// <summary>
/// Review stage executor - performs AI-powered content review.
/// Validates: Policy compliance, Content safety, SEO optimization.
/// MANDATORY before upload - errors BLOCK upload, warnings allow with notice.
/// </summary>
public class ReviewStageExecutor : BaseStageExecutor
{
    private readonly PipelineDbContext _db;
    private readonly IContentReviewService _reviewService;
    private readonly IVersioningService _versioningService;

    public ReviewStageExecutor(
        PipelineDbContext db,
        IContentReviewService reviewService,
        IVersioningService versioningService,
        ILogger<ReviewStageExecutor> logger) : base(logger)
    {
        _db = db;
        _reviewService = reviewService;
        _versioningService = versioningService;
    }

    public override PipelineStage Stage => PipelineStage.Review;
    
    /// <summary>
    /// Review is a critical approval gate.
    /// For PRIMARY language: ALWAYS requires explicit approval before triggering secondary languages.
    /// For SECONDARY languages: Auto-proceeds if no errors.
    /// </summary>
    public override bool RequiresApproval => true;

    public override async Task<bool> ValidatePrerequisitesAsync(Guid languageJobId, CancellationToken ct = default)
    {
        var languageJob = await _db.LanguageJobs
            .FirstOrDefaultAsync(lj => lj.Id == languageJobId, ct);

        if (languageJob == null)
            return false;

        // Review requires video to be complete
        return languageJob.VideoStatus == StageStatus.Completed;
    }

    public override async Task<StageExecutionResult> ExecuteAsync(StageExecutionContext context, CancellationToken ct = default)
    {
        Logger.LogInformation("Executing content review. LanguageJobId={LanguageJobId}, Language={Language}", 
            context.LanguageJobId, context.Language);

        try
        {
            // Get the content for review
            var output = await _db.LanguageJobOutputs
                .FirstOrDefaultAsync(o => o.LanguageJobId == context.LanguageJobId && o.IsActive, ct)
                ?? throw new InvalidOperationException($"No output found for language job {context.LanguageJobId}");

            // Get content text
            string title, description, narration;
            List<string> tags;
            string? thumbnailText;

            if (context.IsPrimaryLanguage)
            {
                var script = await _versioningService.GetActiveScriptVersionAsync(context.JobId, ct)
                    ?? throw new InvalidOperationException($"No script found for job {context.JobId}");
                title = script.Title;
                description = script.Description;
                narration = script.NarrationText;
                tags = script.Tags.Split(',', StringSplitOptions.RemoveEmptyEntries).ToList();
                thumbnailText = script.ThumbnailText;
            }
            else
            {
                var translation = await _versioningService.GetActiveTranslationVersionAsync(context.LanguageJobId, ct)
                    ?? throw new InvalidOperationException($"No translation found for language job {context.LanguageJobId}");
                title = translation.TranslatedTitle;
                description = translation.TranslatedDescription;
                narration = translation.TranslatedNarration;
                tags = translation.TranslatedTags.Split(',', StringSplitOptions.RemoveEmptyEntries).ToList();
                thumbnailText = translation.TranslatedThumbnailText;
            }

            // Run AI review
            var reviewRequest = new ContentReviewRequest
            {
                JobId = context.JobId,
                LanguageJobId = context.LanguageJobId,
                Language = context.Language,
                Title = title,
                Description = description,
                NarrationText = narration,
                Tags = tags,
                ThumbnailText = thumbnailText,
                VideoUrl = output.VideoUrl,
                AudioUrl = output.VoiceUrl
            };

            var reviewResult = await _reviewService.ReviewContentAsync(reviewRequest, ct);

            // Store review result
            var reviewEntity = new ReviewResultEntity
            {
                LanguageJobId = context.LanguageJobId,
                OverallResult = reviewResult.OverallResult,
                TotalChecks = reviewResult.TotalChecks,
                PassedChecks = reviewResult.PassedChecks,
                WarningChecks = reviewResult.WarningChecks,
                ErrorChecks = reviewResult.ErrorChecks,
                YouTubePolicyPassed = reviewResult.Checks.All(c => c.CheckCategory != "Policy" || c.Result != ReviewResult.Error),
                ContentSafetyPassed = reviewResult.Checks.All(c => c.CheckCategory != "Safety" || c.Result != ReviewResult.Error),
                ReviewItemsJson = System.Text.Json.JsonSerializer.Serialize(reviewResult.Checks),
                IsApprovedForUpload = reviewResult.CanProceedToUpload && !context.IsPrimaryLanguage
            };
            _db.ReviewResults.Add(reviewEntity);
            await _db.SaveChangesAsync(ct);

            Logger.LogInformation(
                "Review completed. LanguageJobId={LanguageJobId}, Result={Result}, " +
                "Passed={Passed}, Warnings={Warnings}, Errors={Errors}",
                context.LanguageJobId, reviewResult.OverallResult,
                reviewResult.PassedChecks, reviewResult.WarningChecks, reviewResult.ErrorChecks);

            // Determine the result status
            if (reviewResult.OverallResult == ReviewResult.Error)
            {
                // BLOCK - errors must be fixed
                return new StageExecutionResult
                {
                    Success = false,
                    ResultStatus = StageStatus.Failed,
                    ErrorCode = "REVIEW_ERRORS",
                    ErrorMessage = $"Review found {reviewResult.ErrorChecks} errors that must be fixed",
                    IsRetryable = false, // User must fix manually
                    OutputData = new Dictionary<string, object>
                    {
                        { "ReviewResult", reviewResult.OverallResult.ToString() },
                        { "ErrorCount", reviewResult.ErrorChecks },
                        { "WarningCount", reviewResult.WarningChecks }
                    }
                };
            }

            if (reviewResult.OverallResult == ReviewResult.Warning)
            {
                // ALLOW with notice - for secondary languages auto-proceed, for primary require approval
                if (context.IsPrimaryLanguage)
                {
                    return new StageExecutionResult
                    {
                        Success = true,
                        ResultStatus = StageStatus.AwaitingEdit, // Require human review
                        OutputData = new Dictionary<string, object>
                        {
                            { "ReviewResult", "Warning" },
                            { "WarningCount", reviewResult.WarningChecks },
                            { "Message", "Review passed with warnings. Please review before approving." }
                        }
                    };
                }
                else
                {
                    // Secondary language - auto-proceed with warning logged
                    Logger.LogWarning("Secondary language review passed with warnings. LanguageJobId={LanguageJobId}",
                        context.LanguageJobId);
                }
            }

            // PASSED
            // For primary language: Requires explicit approval
            // For secondary language: Auto-approved for upload
            return new StageExecutionResult
            {
                Success = true,
                ResultStatus = context.IsPrimaryLanguage ? StageStatus.AwaitingEdit : StageStatus.Completed,
                OutputData = new Dictionary<string, object>
                {
                    { "ReviewResult", reviewResult.OverallResult.ToString() },
                    { "PassedChecks", reviewResult.PassedChecks },
                    { "WarningCount", reviewResult.WarningChecks }
                }
            };
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "Review failed. LanguageJobId={LanguageJobId}", context.LanguageJobId);
            return StageExecutionResult.Failed("EXCEPTION", ex.Message, true, 60);
        }
    }
}
