using Microsoft.AspNetCore.Authorization;
using SharedLibrary.Security;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OrchestratorService.Data;
using OrchestratorService.Services.Core;
using SharedLibrary.DTOs;
using SharedLibrary.Enums;
using SharedLibrary.Interfaces;
using SharedLibrary.Models;

namespace OrchestratorService.Controllers;

/// <summary>
/// Content editing controller - handles manual edits and feedback-driven regeneration.
/// Supports: View, Edit, Regenerate with feedback, Version history.
/// IMPORTANT: Manual edits set IsManualOverride=true - system will NOT auto-overwrite.
/// </summary>
[Authorize(Roles = BharatRoles.OperatorOrAbove)]
[ApiController]
[Route("api/[controller]")]
public class ContentController : ControllerBase
{
    private readonly PipelineDbContext _db;
    private readonly IPipelineOrchestratorCore _orchestratorCore;
    private readonly IVersioningService _versioningService;
    private readonly IProvenanceService _provenanceService;
    private readonly ILogger<ContentController> _logger;

    public ContentController(
        PipelineDbContext db,
        IPipelineOrchestratorCore orchestratorCore,
        IVersioningService versioningService,
        IProvenanceService provenanceService,
        ILogger<ContentController> logger)
    {
        _db = db;
        _orchestratorCore = orchestratorCore;
        _versioningService = versioningService;
        _provenanceService = provenanceService;
        _logger = logger;
    }

    // ═══════════════════════════════════════════════════════════════════════════
    // SCRIPT (PRIMARY LANGUAGE)
    // ═══════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Get the current script for a job.
    /// </summary>
    [HttpGet("jobs/{jobId:guid}/script")]
    [ProducesResponseType(typeof(ApiResponse<ScriptDto>), 200)]
    public async Task<IActionResult> GetScript(Guid jobId, CancellationToken ct)
    {
        var script = await _versioningService.GetActiveScriptVersionAsync(jobId, ct);
        if (script == null)
            return NotFound(ApiResponse<ScriptDto>.Fail("No script found."));

        var dto = new ScriptDto
        {
            Id = script.Id,
            Title = script.Title,
            Description = script.Description,
            NarrationText = script.NarrationText,
            Tags = script.Tags.Split(',', StringSplitOptions.RemoveEmptyEntries).ToList(),
            ThumbnailText = script.ThumbnailText,
            WordCount = script.WordCount,
            Version = script.VersionNumber,
            IsEdited = script.IsManualEdit
        };

        return Ok(ApiResponse<ScriptDto>.Ok(dto));
    }

    /// <summary>
    /// Edit the script manually.
    /// Creates a new version - NEVER overwrites.
    /// Sets IsManualEdit=true - system will NOT auto-overwrite during retries.
    /// </summary>
    [HttpPut("jobs/{jobId:guid}/script")]
    [ProducesResponseType(typeof(ApiResponse<ScriptDto>), 200)]
    public async Task<IActionResult> EditScript(
        Guid jobId,
        [FromBody] EditScriptRequest request,
        CancellationToken ct)
    {
        // Check if script is locked
        if (await _versioningService.IsScriptLockedAsync(jobId, ct))
        {
            return BadRequest(ApiResponse<ScriptDto>.Fail("Script is locked. Cannot edit after approval."));
        }

        var currentScript = await _versioningService.GetActiveScriptVersionAsync(jobId, ct);
        if (currentScript == null)
            return NotFound(ApiResponse<ScriptDto>.Fail("No script found to edit."));

        // Create new version with edits (NEVER overwrite)
        var newVersion = await _versioningService.CreateScriptVersionAsync(new CreateScriptVersionRequest
        {
            JobId = jobId,
            Title = request.Title ?? currentScript.Title,
            Description = request.Description ?? currentScript.Description,
            NarrationText = request.NarrationText ?? currentScript.NarrationText,
            Tags = request.Tags != null ? string.Join(",", request.Tags) : currentScript.Tags,
            ThumbnailText = request.ThumbnailText ?? currentScript.ThumbnailText,
            SeoKeywords = currentScript.SeoKeywords,
            ScenesJson = currentScript.ScenesJson,
            IsManualEdit = true, // CRITICAL: Marks as manual edit
            CreatedBy = "User",
            ChangeReason = request.ChangeNote ?? "Manual edit"
        }, ct);

        // Record provenance
        await _provenanceService.RecordHumanActionAsync(new ProvenanceEntry
        {
            JobId = jobId,
            Action = ProvenanceAction.ContentEdited,
            Description = $"Script edited: {request.ChangeNote ?? "Manual edit"}",
            FieldModified = string.Join(", ", GetModifiedFields(request))
        }, ct);

        _logger.LogInformation("Script edited. JobId={JobId}, Version={Version}", jobId, newVersion.VersionNumber);

        return Ok(ApiResponse<ScriptDto>.Ok(new ScriptDto
        {
            Id = newVersion.Id,
            Title = newVersion.Title,
            Description = newVersion.Description,
            NarrationText = newVersion.NarrationText,
            Tags = newVersion.Tags.Split(',', StringSplitOptions.RemoveEmptyEntries).ToList(),
            ThumbnailText = newVersion.ThumbnailText,
            WordCount = newVersion.WordCount,
            Version = newVersion.VersionNumber,
            IsEdited = true
        }));
    }

    /// <summary>
    /// Regenerate script with feedback.
    /// Creates a new version - NEVER overwrites.
    /// </summary>
    [HttpPost("jobs/{jobId:guid}/script/regenerate")]
    [ProducesResponseType(typeof(ApiResponse<ScriptDto>), 202)]
    public async Task<IActionResult> RegenerateScript(
        Guid jobId,
        [FromBody] RegenerateRequest request,
        CancellationToken ct)
    {
        // Check if script is locked
        if (await _versioningService.IsScriptLockedAsync(jobId, ct))
        {
            return BadRequest(ApiResponse<ScriptDto>.Fail("Script is locked. Cannot regenerate after approval."));
        }

        // Find the primary language job
        var languageJob = await _db.LanguageJobs
            .FirstOrDefaultAsync(lj => lj.JobId == jobId && lj.ScriptStatus != StageStatus.Skipped, ct);

        if (languageJob == null)
            return NotFound(ApiResponse<ScriptDto>.Fail("Primary language job not found."));

        // Record feedback provenance
        await _provenanceService.RecordHumanActionAsync(new ProvenanceEntry
        {
            JobId = jobId,
            LanguageJobId = languageJob.Id,
            Stage = PipelineStage.Script,
            Action = ProvenanceAction.FeedbackProvided,
            Description = $"Feedback for script regeneration: {request.Feedback}"
        }, ct);

        // Reset script status to pending for regeneration
        languageJob.ScriptStatus = StageStatus.Pending;
        languageJob.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);

        // Queue regeneration with feedback
        // The feedback will be passed to the script executor via context
        await _orchestratorCore.ExecuteNextStageAsync(languageJob.Id, ct);

        return Accepted(new { message = "Script regeneration queued with feedback." });
    }

    // ═══════════════════════════════════════════════════════════════════════════
    // TRANSLATION (SECONDARY LANGUAGES)
    // ═══════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Get translation for a specific language.
    /// </summary>
    [HttpGet("jobs/{jobId:guid}/languages/{language}/translation")]
    [ProducesResponseType(typeof(ApiResponse<TranslationDto>), 200)]
    public async Task<IActionResult> GetTranslation(Guid jobId, Language language, CancellationToken ct)
    {
        var languageJob = await _db.LanguageJobs
            .FirstOrDefaultAsync(lj => lj.JobId == jobId && lj.Language == language, ct);

        if (languageJob == null)
            return NotFound(ApiResponse<TranslationDto>.Fail("Language job not found."));

        var translation = await _versioningService.GetActiveTranslationVersionAsync(languageJob.Id, ct);
        if (translation == null)
            return NotFound(ApiResponse<TranslationDto>.Fail("No translation found."));

        return Ok(ApiResponse<TranslationDto>.Ok(new TranslationDto
        {
            Id = translation.Id,
            Language = language,
            Title = translation.TranslatedTitle,
            Description = translation.TranslatedDescription,
            NarrationText = translation.TranslatedNarration,
            Tags = translation.TranslatedTags.Split(',', StringSplitOptions.RemoveEmptyEntries).ToList(),
            ThumbnailText = translation.TranslatedThumbnailText,
            WordCount = translation.WordCount,
            Version = translation.VersionNumber,
            IsEdited = translation.IsManualEdit
        }));
    }

    /// <summary>
    /// Edit translation manually.
    /// Creates a new version - NEVER overwrites.
    /// Sets IsManualEdit=true - system will NOT auto-overwrite during retries.
    /// </summary>
    [HttpPut("jobs/{jobId:guid}/languages/{language}/translation")]
    [ProducesResponseType(typeof(ApiResponse<TranslationDto>), 200)]
    public async Task<IActionResult> EditTranslation(
        Guid jobId,
        Language language,
        [FromBody] EditContentRequest request,
        CancellationToken ct)
    {
        var languageJob = await _db.LanguageJobs
            .FirstOrDefaultAsync(lj => lj.JobId == jobId && lj.Language == language, ct);

        if (languageJob == null)
            return NotFound(ApiResponse<TranslationDto>.Fail("Language job not found."));

        var currentTranslation = await _versioningService.GetActiveTranslationVersionAsync(languageJob.Id, ct);
        if (currentTranslation == null)
            return NotFound(ApiResponse<TranslationDto>.Fail("No translation found to edit."));

        // Create new version with edits (NEVER overwrite)
        var newVersion = await _versioningService.CreateTranslationVersionAsync(new CreateTranslationVersionRequest
        {
            LanguageJobId = languageJob.Id,
            ScriptVersionId = currentTranslation.ScriptVersionId,
            TranslatedTitle = request.Title ?? currentTranslation.TranslatedTitle,
            TranslatedDescription = request.Description ?? currentTranslation.TranslatedDescription,
            TranslatedNarration = request.NarrationText ?? currentTranslation.TranslatedNarration,
            TranslatedTags = request.Tags != null ? string.Join(",", request.Tags) : currentTranslation.TranslatedTags,
            TranslatedThumbnailText = currentTranslation.TranslatedThumbnailText,
            TranslatedScenesJson = currentTranslation.TranslatedScenesJson,
            IsManualEdit = true, // CRITICAL: Marks as manual edit
            CreatedBy = "User",
            ChangeReason = request.ChangeNote ?? "Manual edit"
        }, ct);

        // Record provenance
        await _provenanceService.RecordHumanActionAsync(new ProvenanceEntry
        {
            JobId = jobId,
            LanguageJobId = languageJob.Id,
            Language = language,
            Stage = PipelineStage.Translation,
            Action = ProvenanceAction.ContentEdited,
            Description = $"Translation edited: {request.ChangeNote ?? "Manual edit"}"
        }, ct);

        return Ok(ApiResponse<TranslationDto>.Ok(new TranslationDto
        {
            Id = newVersion.Id,
            Language = language,
            Title = newVersion.TranslatedTitle,
            Description = newVersion.TranslatedDescription,
            NarrationText = newVersion.TranslatedNarration,
            Tags = newVersion.TranslatedTags.Split(',', StringSplitOptions.RemoveEmptyEntries).ToList(),
            ThumbnailText = newVersion.TranslatedThumbnailText,
            WordCount = newVersion.WordCount,
            Version = newVersion.VersionNumber,
            IsEdited = true
        }));
    }

    // ═══════════════════════════════════════════════════════════════════════════
    // VERSION HISTORY
    // ═══════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Get script version history.
    /// </summary>
    [HttpGet("jobs/{jobId:guid}/script/versions")]
    [ProducesResponseType(typeof(ApiResponse<List<ContentVersionDto>>), 200)]
    public async Task<IActionResult> GetScriptVersions(Guid jobId, CancellationToken ct)
    {
        var versions = await _versioningService.GetScriptVersionsAsync(jobId, ct);
        
        var dtos = versions.Select(v => new ContentVersionDto
        {
            Id = v.Id,
            VersionNumber = v.VersionNumber,
            ContentType = "Script",
            Source = v.IsManualEdit ? "Human Edit" : "AI Generated",
            CreatedBy = v.CreatedBy ?? "System",
            CreatedAt = v.CreatedAt,
            ChangeNote = v.ChangeReason,
            IsActive = v.IsActive
        }).ToList();

        return Ok(ApiResponse<List<ContentVersionDto>>.Ok(dtos));
    }

    /// <summary>
    /// Get translation version history.
    /// </summary>
    [HttpGet("jobs/{jobId:guid}/languages/{language}/translation/versions")]
    [ProducesResponseType(typeof(ApiResponse<List<ContentVersionDto>>), 200)]
    public async Task<IActionResult> GetTranslationVersions(Guid jobId, Language language, CancellationToken ct)
    {
        var languageJob = await _db.LanguageJobs
            .FirstOrDefaultAsync(lj => lj.JobId == jobId && lj.Language == language, ct);

        if (languageJob == null)
            return NotFound(ApiResponse<List<ContentVersionDto>>.Fail("Language job not found."));

        var versions = await _versioningService.GetTranslationVersionsAsync(languageJob.Id, ct);
        
        var dtos = versions.Select(v => new ContentVersionDto
        {
            Id = v.Id,
            VersionNumber = v.VersionNumber,
            ContentType = "Translation",
            Source = v.IsManualEdit ? "Human Edit" : "AI Localized",
            CreatedBy = v.CreatedBy ?? "System",
            CreatedAt = v.CreatedAt,
            ChangeNote = v.ChangeReason,
            IsActive = v.IsActive
        }).ToList();

        return Ok(ApiResponse<List<ContentVersionDto>>.Ok(dtos));
    }

    /// <summary>
    /// Restore a previous version.
    /// </summary>
    [HttpPost("versions/{versionId:guid}/restore")]
    [ProducesResponseType(200)]
    public async Task<IActionResult> RestoreVersion(
        Guid versionId,
        [FromQuery] VersionType type,
        CancellationToken ct)
    {
        await _versioningService.SetActiveVersionAsync(versionId, type, ct);

        await _provenanceService.RecordHumanActionAsync(new ProvenanceEntry
        {
            Action = ProvenanceAction.VersionRestored,
            Description = $"Restored {type} version {versionId}"
        }, ct);

        return Ok(new { message = $"Version restored successfully." });
    }

    // ═══════════════════════════════════════════════════════════════════════════
    // HELPERS
    // ═══════════════════════════════════════════════════════════════════════════

    private static List<string> GetModifiedFields(EditScriptRequest request)
    {
        var fields = new List<string>();
        if (request.Title != null) fields.Add("Title");
        if (request.Description != null) fields.Add("Description");
        if (request.NarrationText != null) fields.Add("NarrationText");
        if (request.Tags != null) fields.Add("Tags");
        if (request.ThumbnailText != null) fields.Add("ThumbnailText");
        return fields;
    }
}

/// <summary>
/// Translation DTO.
/// </summary>
public record TranslationDto
{
    public Guid Id { get; init; }
    public Language Language { get; init; }
    public string Title { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public string NarrationText { get; init; } = string.Empty;
    public List<string> Tags { get; init; } = [];
    public string? ThumbnailText { get; init; }
    public int WordCount { get; init; }
    public int Version { get; init; }
    public bool IsEdited { get; init; }
}

/// <summary>
/// Request to regenerate content with feedback.
/// </summary>
public record RegenerateRequest
{
    public string Feedback { get; init; } = string.Empty;
}
