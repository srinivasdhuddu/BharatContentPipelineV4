using Microsoft.EntityFrameworkCore;
using OrchestratorService.Data;
using SharedLibrary.DTOs;
using SharedLibrary.Enums;
using SharedLibrary.Interfaces;
using SharedLibrary.Models.Database;

namespace OrchestratorService.Services.StageExecutors;

/// <summary>
/// Translation stage executor - localizes content for non-primary languages.
/// NOTE: This performs LOCALIZATION, not just translation - adjusts tone, cultural context, narration style.
/// </summary>
public class TranslationStageExecutor : BaseStageExecutor
{
    private readonly PipelineDbContext _db;
    private readonly PipelineHttpClients _httpClients;
    private readonly IVersioningService _versioningService;

    public TranslationStageExecutor(
        PipelineDbContext db,
        PipelineHttpClients httpClients,
        IVersioningService versioningService,
        ILogger<TranslationStageExecutor> logger) : base(logger)
    {
        _db = db;
        _httpClients = httpClients;
        _versioningService = versioningService;
    }

    public override PipelineStage Stage => PipelineStage.Translation;

    /// <summary>
    /// Translation does not require explicit approval - auto-proceeds.
    /// Quality review happens at the Review stage.
    /// </summary>
    public override bool RequiresApproval => false;

    public override bool CanSkip(Language language, Guid jobId)
    {
        // English doesn't need translation if it's the source language
        // Primary language scripts don't need translation (they are the source)
        return language == Language.English;
    }

    public override async Task<bool> ValidatePrerequisitesAsync(Guid languageJobId, CancellationToken ct = default)
    {
        var languageJob = await _db.LanguageJobs
            .FirstOrDefaultAsync(lj => lj.Id == languageJobId, ct);

        if (languageJob == null)
            return false;

        // Check if script is complete (either for this language or primary)
        // For secondary languages, check that primary script exists and is locked
        var scriptVersion = await _versioningService.GetActiveScriptVersionAsync(languageJob.JobId, ct);
        
        return scriptVersion != null;
    }

    public override async Task<StageExecutionResult> ExecuteAsync(StageExecutionContext context, CancellationToken ct = default)
    {
        Logger.LogInformation("Executing translation/localization. JobId={JobId}, Language={Language}", 
            context.JobId, context.Language);

        try
        {
            // Get the source script
            var scriptVersion = await _versioningService.GetActiveScriptVersionAsync(context.JobId, ct)
                ?? throw new InvalidOperationException($"No active script found for job {context.JobId}");

            // Check if script is locked (required for secondary languages)
            if (!context.IsPrimaryLanguage && !await _versioningService.IsScriptLockedAsync(context.JobId, ct))
            {
                Logger.LogWarning("Script not locked for secondary language. JobId={JobId}", context.JobId);
                return StageExecutionResult.Failed("SCRIPT_NOT_LOCKED", 
                    "Primary script must be approved and locked before translation");
            }

            // Check for existing active translation (for retries/regeneration)
            var existingTranslation = await _versioningService.GetActiveTranslationVersionAsync(context.LanguageJobId, ct);

            // Call Translation Service for localization
            var localizationResult = await _httpClients.TranslateContentAsync(
                scriptVersion,
                context.Language,
                context.CustomPrompt,
                ct);

            if (localizationResult == null)
            {
                return StageExecutionResult.Failed("TRANSLATION_FAILED", "Translation service returned null");
            }

            // Create new translation version (NEVER overwrite)
            var translationVersion = await _versioningService.CreateTranslationVersionAsync(
                new CreateTranslationVersionRequest
                {
                    LanguageJobId = context.LanguageJobId,
                    ScriptVersionId = scriptVersion.Id,
                    TranslatedTitle = localizationResult.TranslatedTitle,
                    TranslatedDescription = localizationResult.TranslatedDescription,
                    TranslatedNarration = localizationResult.TranslatedNarration,
                    TranslatedTags = string.Join(",", localizationResult.TranslatedTags),
                    TranslatedThumbnailText = localizationResult.TranslatedThumbnailText,
                    TranslatedScenesJson = localizationResult.TranslatedScenesJson,
                    IsManualEdit = false,
                    CreatedBy = "System",
                    ChangeReason = context.IsRetry ? "Retry localization" : 
                        (context.CustomPrompt != null ? "Regenerated with feedback" : "Initial localization"),
                    TranslationService = "Azure/Claude",
                    TranslationCostUsd = 0.005m,
                    CharactersTranslated = localizationResult.TranslatedNarration.Length
                }, ct);

            Logger.LogInformation("Translation completed. LanguageJobId={LanguageJobId}, VersionId={VersionId}", 
                context.LanguageJobId, translationVersion.Id);

            return StageExecutionResult.Succeeded(0.005m, new Dictionary<string, object>
            {
                { "TranslationVersionId", translationVersion.Id },
                { "CharacterCount", localizationResult.TranslatedNarration.Length }
            });
        }
        catch (HttpRequestException ex)
        {
            var errorCode = GetErrorCode(ex);
            Logger.LogError(ex, "Translation HTTP error. LanguageJobId={LanguageJobId}, ErrorCode={ErrorCode}", 
                context.LanguageJobId, errorCode);
            return StageExecutionResult.Failed(errorCode, ex.Message, errorCode == "429" || errorCode == "SERVICE_UNAVAILABLE");
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "Translation failed. LanguageJobId={LanguageJobId}", context.LanguageJobId);
            return StageExecutionResult.Failed("EXCEPTION", ex.Message);
        }
    }
}
