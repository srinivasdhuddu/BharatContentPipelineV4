using Microsoft.EntityFrameworkCore;
using OrchestratorService.Data;
using SharedLibrary.Enums;
using SharedLibrary.Interfaces;
using SharedLibrary.Models.Database;

namespace OrchestratorService.Services.StageExecutors;

/// <summary>
/// Voice stage executor - generates voice narration for the content.
/// Supports configurable emotion, speed, and tone per language.
/// </summary>
public class VoiceStageExecutor : BaseStageExecutor
{
    private readonly PipelineDbContext _db;
    private readonly PipelineHttpClients _httpClients;
    private readonly IVersioningService _versioningService;

    public VoiceStageExecutor(
        PipelineDbContext db,
        PipelineHttpClients httpClients,
        IVersioningService versioningService,
        ILogger<VoiceStageExecutor> logger) : base(logger)
    {
        _db = db;
        _httpClients = httpClients;
        _versioningService = versioningService;
    }

    public override PipelineStage Stage => PipelineStage.Voice;
    
    /// <summary>
    /// Voice does not require explicit approval - auto-proceeds.
    /// Quality review happens at the Review stage.
    /// </summary>
    public override bool RequiresApproval => false;

    public override async Task<bool> ValidatePrerequisitesAsync(Guid languageJobId, CancellationToken ct = default)
    {
        var languageJob = await _db.LanguageJobs
            .FirstOrDefaultAsync(lj => lj.Id == languageJobId, ct);

        if (languageJob == null)
            return false;

        // Voice requires either:
        // 1. Script to be complete (for primary language)
        // 2. Translation to be complete (for secondary languages)
        if (languageJob.ScriptStatus != StageStatus.Skipped)
        {
            // Primary language - check script
            return languageJob.ScriptStatus == StageStatus.Completed;
        }
        else
        {
            // Secondary language - check translation
            return languageJob.TranslationStatus == StageStatus.Completed ||
                   languageJob.TranslationStatus == StageStatus.Skipped;
        }
    }

    public override async Task<StageExecutionResult> ExecuteAsync(StageExecutionContext context, CancellationToken ct = default)
    {
        Logger.LogInformation("Executing voice generation. LanguageJobId={LanguageJobId}, Language={Language}", 
            context.LanguageJobId, context.Language);

        try
        {
            // Get the narration text
            string narrationText;
            
            // CRITICAL FIX: Use language to determine narration source, NOT IsPrimaryLanguage flag
            // English uses the original script; all other languages use translated narration
            bool useOriginalScript = context.Language == Language.English;
            
            if (useOriginalScript)
            {
                // English: Use the script's original narration
                var scriptVersion = await _versioningService.GetActiveScriptVersionAsync(context.JobId, ct)
                    ?? throw new InvalidOperationException($"No active script found for job {context.JobId}");
                narrationText = scriptVersion.NarrationText;
                Logger.LogInformation("Using original English script narration. JobId={JobId}", context.JobId);
            }
            else
            {
                // Non-English: Use the translated narration
                var translationVersion = await _versioningService.GetActiveTranslationVersionAsync(context.LanguageJobId, ct)
                    ?? throw new InvalidOperationException($"No active translation found for language job {context.LanguageJobId}");
                narrationText = translationVersion.TranslatedNarration;
                Logger.LogInformation("Using translated narration for {Language}. LanguageJobId={LanguageJobId}", 
                    context.Language, context.LanguageJobId);
            }

            if (string.IsNullOrWhiteSpace(narrationText))
            {
                return StageExecutionResult.Failed("NO_NARRATION", "No narration text available for voice generation");
            }

            // Get voice settings for this language
            var voiceSettings = GetVoiceSettings(context.Language);

            // Call Voice Service
            var voiceResult = await _httpClients.GenerateVoiceAsync(
                context.LanguageJobId,
                narrationText,
                context.Language,
                voiceSettings,
                ct);

            if (voiceResult == null || string.IsNullOrEmpty(voiceResult.AudioFilePath))
            {
                return StageExecutionResult.Failed("VOICE_GENERATION_FAILED", "Voice service returned no audio");
            }

            // Update the language job output
            var output = await GetOrCreateOutputAsync(context.LanguageJobId, ct);
            output.VoiceFilePath = voiceResult.AudioFilePath;
            output.VoiceUrl = voiceResult.AudioUrl;
            output.VoiceId = voiceResult.VoiceId;
            output.VoiceDurationSeconds = voiceResult.DurationSeconds;
            output.VoiceEmotion = voiceSettings.Emotion;
            output.VoiceSpeed = voiceSettings.Speed;
            await _db.SaveChangesAsync(ct);

            Logger.LogInformation("Voice generated. LanguageJobId={LanguageJobId}, Duration={Duration}s", 
                context.LanguageJobId, voiceResult.DurationSeconds);

            return StageExecutionResult.Succeeded(voiceResult.CostUsd, new Dictionary<string, object>
            {
                { "AudioFilePath", voiceResult.AudioFilePath },
                { "DurationSeconds", voiceResult.DurationSeconds ?? 0 }
            }, narrationText.Length);
        }
        catch (HttpRequestException ex)
        {
            var errorCode = GetErrorCode(ex);
            Logger.LogError(ex, "Voice generation HTTP error. LanguageJobId={LanguageJobId}, ErrorCode={ErrorCode}", 
                context.LanguageJobId, errorCode);
            
            // Special handling for voice model errors - suggest fallback
            if (errorCode == "SERVICE_UNAVAILABLE" || ex.Message.Contains("model"))
            {
                return StageExecutionResult.Failed("VOICE_MODEL_UNAVAILABLE", 
                    $"Voice model unavailable: {ex.Message}", true, 120);
            }
            
            return StageExecutionResult.Failed(errorCode, ex.Message, errorCode == "429" || errorCode == "SERVICE_UNAVAILABLE");
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "Voice generation failed. LanguageJobId={LanguageJobId}", context.LanguageJobId);
            return StageExecutionResult.Failed("EXCEPTION", ex.Message);
        }
    }

    private static VoiceSettings GetVoiceSettings(Language language)
    {
        // Default settings - can be made configurable per job
        return new VoiceSettings
        {
            Emotion = "neutral",
            Speed = 1.0f,
            Tone = "professional",
            VoiceId = GetDefaultVoiceId(language)
        };
    }

    private static string GetDefaultVoiceId(Language language)
    {
        return language switch
        {
            Language.Hindi => "hi_male_1",
            Language.Telugu => "te_male_1",
            Language.Tamil => "ta_male_1",
            Language.Kannada => "kn_male_1",
            Language.Malayalam => "ml_male_1",
            Language.Marathi => "mr_male_1",
            Language.Bengali => "bn_male_1",
            Language.Gujarati => "gu_male_1",
            Language.Punjabi => "pa_male_1",
            Language.Odia => "or_male_1",
            Language.English => "en_male_1",
            _ => "en_male_1"
        };
    }

    private async Task<LanguageJobOutputEntity> GetOrCreateOutputAsync(Guid languageJobId, CancellationToken ct)
    {
        var output = await _db.LanguageJobOutputs
            .FirstOrDefaultAsync(o => o.LanguageJobId == languageJobId && o.IsActive, ct);

        if (output == null)
        {
            output = new LanguageJobOutputEntity
            {
                LanguageJobId = languageJobId,
                VersionNumber = 1,
                IsActive = true
            };
            _db.LanguageJobOutputs.Add(output);
        }

        return output;
    }
}

/// <summary>
/// Voice settings for TTS generation.
/// </summary>
public class VoiceSettings
{
    public string Emotion { get; set; } = "neutral";
    public float Speed { get; set; } = 1.0f;
    public string Tone { get; set; } = "professional";
    public string VoiceId { get; set; } = string.Empty;
}

/// <summary>
/// Result from voice generation service.
/// </summary>
public class VoiceGenerationResult
{
    public string AudioFilePath { get; set; } = string.Empty;
    public string? AudioUrl { get; set; }
    public string VoiceId { get; set; } = string.Empty;
    public double? DurationSeconds { get; set; }
    public decimal? CostUsd { get; set; }
}
