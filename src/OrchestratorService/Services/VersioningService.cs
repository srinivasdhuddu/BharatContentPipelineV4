using Microsoft.EntityFrameworkCore;
using OrchestratorService.Data;
using SharedLibrary.Enums;
using SharedLibrary.Interfaces;
using SharedLibrary.Models;
using SharedLibrary.Models.Database;

namespace OrchestratorService.Services;

/// <summary>
/// Versioning service implementation - NEVER overwrites, always creates new versions.
/// This is critical for zero data loss requirement.
/// </summary>
public class VersioningService : IVersioningService
{
    private readonly PipelineDbContext _db;
    private readonly ILogger<VersioningService> _logger;

    public VersioningService(PipelineDbContext db, ILogger<VersioningService> logger)
    {
        _db = db;
        _logger = logger;
    }

    /// <summary>
    /// Create a new script version - NEVER modifies existing versions.
    /// </summary>
    public async Task<ScriptVersionEntity> CreateScriptVersionAsync(
        CreateScriptVersionRequest request, 
        CancellationToken ct = default)
    {
        // Get the current highest version number
        var currentMaxVersion = await _db.ScriptVersions
            .Where(sv => sv.JobId == request.JobId)
            .MaxAsync(sv => (int?)sv.VersionNumber, ct) ?? 0;

        // Get previous active version for reference
        var previousActive = await _db.ScriptVersions
            .Where(sv => sv.JobId == request.JobId && sv.IsActive)
            .FirstOrDefaultAsync(ct);

        // Deactivate previous version (but don't delete!)
        if (previousActive != null)
        {
            previousActive.IsActive = false;
        }

        // Create new version
        var newVersion = new ScriptVersionEntity
        {
            JobId = request.JobId,
            VersionNumber = currentMaxVersion + 1,
            IsActive = true,
            Title = request.Title,
            Description = request.Description,
            NarrationText = request.NarrationText,
            Tags = request.Tags,
            ThumbnailText = request.ThumbnailText,
            SeoKeywords = request.SeoKeywords,
            ScenesJson = request.ScenesJson,
            WordCount = request.NarrationText.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length,
            IsManualEdit = request.IsManualEdit,
            CreatedBy = request.CreatedBy,
            ChangeReason = request.ChangeReason,
            PreviousVersionId = previousActive?.Id,
            AiModel = request.AiModel,
            GenerationPrompt = request.GenerationPrompt,
            GenerationCostUsd = request.GenerationCostUsd,
            TokensUsed = request.TokensUsed,
            CreatedAt = DateTime.UtcNow
        };

        _db.ScriptVersions.Add(newVersion);
        await _db.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Created script version. JobId={JobId}, Version={Version}, IsManualEdit={IsManualEdit}",
            request.JobId, newVersion.VersionNumber, request.IsManualEdit);

        return newVersion;
    }

    /// <summary>
    /// Create a new translation version - NEVER modifies existing versions.
    /// </summary>
    public async Task<TranslationVersionEntity> CreateTranslationVersionAsync(
        CreateTranslationVersionRequest request, 
        CancellationToken ct = default)
    {
        // Get the current highest version number
        var currentMaxVersion = await _db.TranslationVersions
            .Where(tv => tv.LanguageJobId == request.LanguageJobId)
            .MaxAsync(tv => (int?)tv.VersionNumber, ct) ?? 0;

        // Get previous active version
        var previousActive = await _db.TranslationVersions
            .Where(tv => tv.LanguageJobId == request.LanguageJobId && tv.IsActive)
            .FirstOrDefaultAsync(ct);

        // Deactivate previous version (but don't delete!)
        if (previousActive != null)
        {
            previousActive.IsActive = false;
        }

        // Create new version
        var newVersion = new TranslationVersionEntity
        {
            LanguageJobId = request.LanguageJobId,
            ScriptVersionId = request.ScriptVersionId,
            VersionNumber = currentMaxVersion + 1,
            IsActive = true,
            TranslatedTitle = request.TranslatedTitle,
            TranslatedDescription = request.TranslatedDescription,
            TranslatedNarration = request.TranslatedNarration,
            TranslatedTags = request.TranslatedTags,
            TranslatedThumbnailText = request.TranslatedThumbnailText,
            TranslatedScenesJson = request.TranslatedScenesJson,
            WordCount = request.TranslatedNarration.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length,
            IsManualEdit = request.IsManualEdit,
            CreatedBy = request.CreatedBy,
            ChangeReason = request.ChangeReason,
            PreviousVersionId = previousActive?.Id,
            TranslationService = request.TranslationService,
            TranslationCostUsd = request.TranslationCostUsd,
            CharactersTranslated = request.CharactersTranslated,
            CreatedAt = DateTime.UtcNow
        };

        _db.TranslationVersions.Add(newVersion);
        await _db.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Created translation version. LanguageJobId={LanguageJobId}, Version={Version}, IsManualEdit={IsManualEdit}",
            request.LanguageJobId, newVersion.VersionNumber, request.IsManualEdit);

        return newVersion;
    }

    public async Task<List<ScriptVersionEntity>> GetScriptVersionsAsync(Guid jobId, CancellationToken ct = default)
    {
        return await _db.ScriptVersions
            .Where(sv => sv.JobId == jobId)
            .OrderByDescending(sv => sv.VersionNumber)
            .ToListAsync(ct);
    }

    public async Task<List<TranslationVersionEntity>> GetTranslationVersionsAsync(Guid languageJobId, CancellationToken ct = default)
    {
        return await _db.TranslationVersions
            .Where(tv => tv.LanguageJobId == languageJobId)
            .OrderByDescending(tv => tv.VersionNumber)
            .ToListAsync(ct);
    }

    public async Task<ScriptVersionEntity?> GetActiveScriptVersionAsync(Guid jobId, CancellationToken ct = default)
    {
        return await _db.ScriptVersions
            .Where(sv => sv.JobId == jobId && sv.IsActive)
            .FirstOrDefaultAsync(ct);
    }

    public async Task<TranslationVersionEntity?> GetActiveTranslationVersionAsync(Guid languageJobId, CancellationToken ct = default)
    {
        return await _db.TranslationVersions
            .Where(tv => tv.LanguageJobId == languageJobId && tv.IsActive)
            .FirstOrDefaultAsync(ct);
    }

    public async Task SetActiveVersionAsync(Guid versionId, VersionType type, CancellationToken ct = default)
    {
        if (type == VersionType.Script)
        {
            var version = await _db.ScriptVersions.FirstOrDefaultAsync(sv => sv.Id == versionId, ct)
                ?? throw new KeyNotFoundException($"Script version {versionId} not found");

            // Deactivate all other versions for this job
            var otherVersions = await _db.ScriptVersions
                .Where(sv => sv.JobId == version.JobId && sv.IsActive && sv.Id != versionId)
                .ToListAsync(ct);

            foreach (var other in otherVersions)
            {
                other.IsActive = false;
            }

            version.IsActive = true;
            await _db.SaveChangesAsync(ct);

            _logger.LogInformation("Set active script version. JobId={JobId}, Version={Version}", 
                version.JobId, version.VersionNumber);
        }
        else
        {
            var version = await _db.TranslationVersions.FirstOrDefaultAsync(tv => tv.Id == versionId, ct)
                ?? throw new KeyNotFoundException($"Translation version {versionId} not found");

            // Deactivate all other versions for this language job
            var otherVersions = await _db.TranslationVersions
                .Where(tv => tv.LanguageJobId == version.LanguageJobId && tv.IsActive && tv.Id != versionId)
                .ToListAsync(ct);

            foreach (var other in otherVersions)
            {
                other.IsActive = false;
            }

            version.IsActive = true;
            await _db.SaveChangesAsync(ct);

            _logger.LogInformation("Set active translation version. LanguageJobId={LanguageJobId}, Version={Version}", 
                version.LanguageJobId, version.VersionNumber);
        }
    }

    public async Task LockScriptVersionAsync(Guid scriptVersionId, CancellationToken ct = default)
    {
        var version = await _db.ScriptVersions.FirstOrDefaultAsync(sv => sv.Id == scriptVersionId, ct)
            ?? throw new KeyNotFoundException($"Script version {scriptVersionId} not found");

        // Add a provenance entry for the lock
        var job = await _db.Jobs.FirstOrDefaultAsync(j => j.Id == version.JobId, ct);
        if (job != null)
        {
            // Mark the job's content status as locked
            job.ContentStatus = SharedLibrary.Models.ContentStatus.Locked;
            job.UpdatedAt = DateTime.UtcNow;
        }

        await _db.SaveChangesAsync(ct);

        _logger.LogInformation("Script version locked. JobId={JobId}, VersionId={VersionId}", 
            version.JobId, scriptVersionId);
    }

    public async Task<bool> IsScriptLockedAsync(Guid jobId, CancellationToken ct = default)
    {
        var job = await _db.Jobs.FirstOrDefaultAsync(j => j.Id == jobId, ct);
        return job?.ContentStatus == SharedLibrary.Models.ContentStatus.Locked;
    }
}
