using Microsoft.EntityFrameworkCore;
using OrchestratorService.Data;
using SharedLibrary.Enums;
using SharedLibrary.Interfaces;
using SharedLibrary.Models.Database;

namespace OrchestratorService.Services.StageExecutors;

/// <summary>
/// Script stage executor - generates the primary script for the job.
/// Primary language is the source of truth - this script gets locked after approval.
/// </summary>
public class ScriptStageExecutor : BaseStageExecutor
{
    private readonly PipelineDbContext _db;
    private readonly PipelineHttpClients _httpClients;
    private readonly IVersioningService _versioningService;

    public ScriptStageExecutor(
        PipelineDbContext db,
        PipelineHttpClients httpClients,
        IVersioningService versioningService,
        ILogger<ScriptStageExecutor> logger) : base(logger)
    {
        _db = db;
        _httpClients = httpClients;
        _versioningService = versioningService;
    }

    public override PipelineStage Stage => PipelineStage.Script;

    /// <summary>
    /// Script stage requires approval for primary language before proceeding.
    /// This is a critical approval gate.
    /// </summary>
    public override bool RequiresApproval => true;

    public override bool CanSkip(Language language, Guid jobId)
    {
        // Script stage can be skipped for secondary languages
        // (they use the primary language's locked script)
        // This is determined by checking if job already has a locked script
        var hasLockedScript = _db.ScriptVersions
            .Any(sv => sv.JobId == jobId && sv.IsActive);
        
        // For secondary languages, check if there's already a script
        return hasLockedScript;
    }

    public override async Task<bool> ValidatePrerequisitesAsync(Guid languageJobId, CancellationToken ct = default)
    {
        var languageJob = await _db.LanguageJobs
            .Include(lj => lj.Job)
            .FirstOrDefaultAsync(lj => lj.Id == languageJobId, ct);

        if (languageJob?.Job == null)
            return false;

        // Script stage has no prerequisites (it's the first stage)
        // But we need a valid job with topic
        return !string.IsNullOrEmpty(languageJob.Job.Topic);
    }

    public override async Task<StageExecutionResult> ExecuteAsync(StageExecutionContext context, CancellationToken ct = default)
    {
        Logger.LogInformation("Executing script generation. JobId={JobId}, Language={Language}", 
            context.JobId, context.Language);

        try
        {
            // Get the job details
            var job = await _db.Jobs.FirstOrDefaultAsync(j => j.Id == context.JobId, ct)
                ?? throw new InvalidOperationException($"Job {context.JobId} not found.");

            // Check if script already exists and is locked
            if (await _versioningService.IsScriptLockedAsync(context.JobId, ct))
            {
                Logger.LogInformation("Script is already locked. JobId={JobId}", context.JobId);
                return StageExecutionResult.Skipped();
            }

            // Check for existing active script (for retries/regeneration)
            var existingVersion = await _versioningService.GetActiveScriptVersionAsync(context.JobId, ct);

            // Build the generation prompt
            var prompt = BuildGenerationPrompt(job, context.CustomPrompt);

            // Call the Script Service to generate
            var generatedScript = await _httpClients.GenerateScriptAsync(
                new SharedLibrary.DTOs.CreateJobRequest
                {
                    Topic = job.Topic,
                    Niche = job.Niche,
                    ToneStyle = job.ToneStyle,
                    DurationMinutes = job.DurationMinutes > 0 ? job.DurationMinutes : 6,
                    PrimaryLanguage = context.Language
                },
                context.JobId,
                ct);

            if (generatedScript == null)
            {
                return StageExecutionResult.Failed("GENERATION_FAILED", "Script generation returned null");
            }

            // Create new script version (NEVER overwrite)
            var scriptVersion = await _versioningService.CreateScriptVersionAsync(new CreateScriptVersionRequest
            {
                JobId = context.JobId,
                Title = generatedScript.Title,
                Description = generatedScript.Description,
                NarrationText = generatedScript.NarrationText,
                Tags = string.Join(",", generatedScript.Tags),
                ThumbnailText = generatedScript.ThumbnailText,
                SeoKeywords = string.Join(",", generatedScript.SEOKeywords),
                ScenesJson = null, // Scenes are optional - can be added later
                IsManualEdit = false,
                CreatedBy = "System",
                ChangeReason = context.IsRetry ? "Retry generation" : (context.CustomPrompt != null ? "Regenerated with feedback" : "Initial generation"),
                AiModel = "gpt-4o",
                GenerationPrompt = prompt,
                GenerationCostUsd = 0.01m, // Estimate
                TokensUsed = 2000 // Estimate
            }, ct);

            Logger.LogInformation("Script generated successfully. JobId={JobId}, VersionId={VersionId}", 
                context.JobId, scriptVersion.Id);

            // CRITICAL: Detach the job entity to prevent concurrency conflicts
            // The job was loaded at the start and may have been modified by UI polling
            _db.Entry(job).State = EntityState.Detached;

            // Update the job's Script reference - directly add/update Script entity without touching Job
            // This avoids concurrency conflicts with the Job entity
            var existingScript = await _db.Scripts.FirstOrDefaultAsync(s => s.JobId == context.JobId, ct);
            
            if (existingScript != null)
            {
                // Update existing script
                existingScript.Title = scriptVersion.Title;
                existingScript.Description = scriptVersion.Description;
                existingScript.NarrationText = scriptVersion.NarrationText;
                existingScript.Tags = scriptVersion.Tags.Split(',', StringSplitOptions.RemoveEmptyEntries).ToList();
                existingScript.ThumbnailText = scriptVersion.ThumbnailText;
                existingScript.SEOKeywords = scriptVersion.SeoKeywords.Split(',', StringSplitOptions.RemoveEmptyEntries).ToList();
                existingScript.CreatedAt = DateTime.UtcNow;
            }
            else
            {
                // Create new script directly - don't use navigation property
                var newScript = new SharedLibrary.Models.Script
                {
                    Id = Guid.NewGuid(),
                    JobId = context.JobId,
                    Title = scriptVersion.Title,
                    Description = scriptVersion.Description,
                    NarrationText = scriptVersion.NarrationText,
                    Tags = scriptVersion.Tags.Split(',', StringSplitOptions.RemoveEmptyEntries).ToList(),
                    ThumbnailText = scriptVersion.ThumbnailText,
                    SEOKeywords = scriptVersion.SeoKeywords.Split(',', StringSplitOptions.RemoveEmptyEntries).ToList()
                };
                _db.Scripts.Add(newScript);
            }
            
            await _db.SaveChangesAsync(ct);

            return StageExecutionResult.Succeeded(0.01m, new Dictionary<string, object>
            {
                { "ScriptVersionId", scriptVersion.Id },
                { "Title", scriptVersion.Title },
                { "WordCount", scriptVersion.WordCount }
            });
        }
        catch (HttpRequestException ex)
        {
            var errorCode = GetErrorCode(ex);
            Logger.LogError(ex, "Script generation HTTP error. JobId={JobId}, ErrorCode={ErrorCode}", 
                context.JobId, errorCode);
            return StageExecutionResult.Failed(errorCode, ex.Message, errorCode == "429" || errorCode == "SERVICE_UNAVAILABLE");
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "Script generation failed. JobId={JobId}", context.JobId);
            return StageExecutionResult.Failed("EXCEPTION", ex.Message);
        }
    }

    private static string BuildGenerationPrompt(SharedLibrary.Models.PipelineJob job, string? customPrompt)
    {
        var basePrompt = $"Generate a video script about: {job.Topic}\nNiche: {job.Niche}\nTone: {job.ToneStyle}";
        
        if (!string.IsNullOrEmpty(customPrompt))
        {
            basePrompt += $"\n\nAdditional instructions: {customPrompt}";
        }
        
        return basePrompt;
    }
}
