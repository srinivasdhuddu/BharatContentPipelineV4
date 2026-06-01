using Microsoft.EntityFrameworkCore;
using OrchestratorService.Data;
using SharedLibrary.Enums;
using SharedLibrary.Interfaces;
using SharedLibrary.Models.Database;

namespace OrchestratorService.Services;

/// <summary>
/// Provenance service implementation - tracks all human and system actions.
/// Maintains complete audit trail for compliance and debugging.
/// </summary>
public class ProvenanceService : IProvenanceService
{
    private readonly PipelineDbContext _db;
    private readonly ILogger<ProvenanceService> _logger;

    public ProvenanceService(PipelineDbContext db, ILogger<ProvenanceService> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task RecordSystemActionAsync(ProvenanceEntry entry, CancellationToken ct = default)
    {
        entry.IsHumanAction = false;
        await RecordEntryAsync(entry, ct);
    }

    public async Task RecordHumanActionAsync(ProvenanceEntry entry, CancellationToken ct = default)
    {
        entry.IsHumanAction = true;
        await RecordEntryAsync(entry, ct);
    }

    private async Task RecordEntryAsync(ProvenanceEntry entry, CancellationToken ct)
    {
        var entity = new ProvenanceEntryEntity
        {
            JobId = entry.JobId,
            LanguageJobId = entry.LanguageJobId,
            LanguageCode = entry.LanguageCode,
            Stage = entry.Stage?.ToString() ?? "Job",
            Action = entry.Action.ToString(),
            Description = entry.Description,
            FieldModified = entry.FieldModified,
            OldValueJson = entry.OldValue,
            NewValueJson = entry.NewValue,
            IsHumanAction = entry.IsHumanAction,
            UserId = entry.UserId,
            UserName = entry.UserName,
            IpAddress = entry.IpAddress,
            UserAgent = entry.UserAgent,
            ReviewDurationSeconds = entry.ReviewDuration.HasValue ? (int)entry.ReviewDuration.Value.TotalSeconds : null,
            MetadataJson = entry.Metadata.Count > 0 
                ? System.Text.Json.JsonSerializer.Serialize(entry.Metadata) 
                : null,
            CreatedAt = entry.CreatedAt
        };

        _db.ProvenanceEntries.Add(entity);
        await _db.SaveChangesAsync(ct);

        _logger.LogDebug(
            "Recorded provenance. JobId={JobId}, Action={Action}, IsHuman={IsHuman}",
            entry.JobId, entry.Action, entry.IsHumanAction);
    }

    public async Task<List<ProvenanceEntry>> GetJobHistoryAsync(Guid jobId, CancellationToken ct = default)
    {
        var entities = await _db.ProvenanceEntries
            .Where(pe => pe.JobId == jobId)
            .OrderByDescending(pe => pe.CreatedAt)
            .ToListAsync(ct);

        return entities.Select(MapToEntry).ToList();
    }

    public async Task<List<ProvenanceEntry>> GetLanguageJobHistoryAsync(Guid languageJobId, CancellationToken ct = default)
    {
        var entities = await _db.ProvenanceEntries
            .Where(pe => pe.LanguageJobId == languageJobId)
            .OrderByDescending(pe => pe.CreatedAt)
            .ToListAsync(ct);

        return entities.Select(MapToEntry).ToList();
    }

    public async Task<HumanInvolvementSummary> GetHumanInvolvementSummaryAsync(Guid jobId, CancellationToken ct = default)
    {
        var allActions = await _db.ProvenanceEntries
            .Where(pe => pe.JobId == jobId)
            .ToListAsync(ct);
            
        var humanActions = allActions.Where(a => a.IsHumanAction).ToList();
        var systemActions = allActions.Where(a => !a.IsHumanAction).ToList();

        var summary = new HumanInvolvementSummary
        {
            JobId = jobId,
            TotalHumanActions = humanActions.Count,
            EditsCount = humanActions.Count(a => a.Action == ProvenanceAction.ContentEdited.ToString()),
            ApprovalsCount = humanActions.Count(a => a.Action == ProvenanceAction.ContentApproved.ToString() ||
                                                       a.Action == ProvenanceAction.PrimaryLanguageApproved.ToString() ||
                                                       a.Action == ProvenanceAction.UploadApproved.ToString()),
            RejectionsCount = humanActions.Count(a => a.Action == ProvenanceAction.ContentRejected.ToString() ||
                                                        a.Action == ProvenanceAction.UploadRejected.ToString()),
            FeedbackCount = humanActions.Count(a => a.Action == ProvenanceAction.FeedbackProvided.ToString()),
            ManualRetriesCount = humanActions.Count(a => a.Action == ProvenanceAction.ManualRetryTriggered.ToString()),
            TotalReviewTime = TimeSpan.FromSeconds(humanActions
                .Where(a => a.ReviewDurationSeconds.HasValue)
                .Sum(a => a.ReviewDurationSeconds!.Value)),
            RecentActions = humanActions
                .OrderByDescending(a => a.CreatedAt)
                .Take(10)
                .Select(MapToEntry)
                .ToList(),
            // Calculate automation rate as system actions / total actions
            AutomationRate = allActions.Count > 0 
                ? (double)systemActions.Count / allActions.Count 
                : 1.0
        };

        // Group by language
        var languageJobs = await _db.LanguageJobs
            .Where(lj => lj.JobId == jobId)
            .ToListAsync(ct);

        foreach (var lj in languageJobs)
        {
            var langActions = humanActions.Count(a => a.LanguageJobId == lj.Id);
            if (langActions > 0)
            {
                summary.ActionsByLanguage[lj.Language] = langActions;
            }
        }

        // Group by stage
        foreach (var stage in Enum.GetValues<PipelineStage>())
        {
            var stageActions = humanActions.Count(a => a.Stage == stage.ToString());
            if (stageActions > 0)
            {
                summary.ActionsByStage[stage] = stageActions;
            }
        }

        return summary;
    }

    private static ProvenanceEntry MapToEntry(ProvenanceEntryEntity entity)
    {
        Enum.TryParse<PipelineStage>(entity.Stage, out var stage);
        Enum.TryParse<ProvenanceAction>(entity.Action, out var action);

        return new ProvenanceEntry
        {
            JobId = entity.JobId,
            LanguageJobId = entity.LanguageJobId,
            LanguageCode = entity.LanguageCode ?? string.Empty,
            Stage = stage,
            Action = action,
            Description = entity.Description ?? string.Empty,
            FieldModified = entity.FieldModified,
            OldValue = entity.OldValueJson,
            NewValue = entity.NewValueJson,
            IsHumanAction = entity.IsHumanAction,
            UserId = entity.UserId,
            UserName = entity.UserName,
            IpAddress = entity.IpAddress,
            UserAgent = entity.UserAgent,
            ReviewDuration = entity.ReviewDurationSeconds.HasValue 
                ? TimeSpan.FromSeconds(entity.ReviewDurationSeconds.Value) 
                : null,
            CreatedAt = entity.CreatedAt,
            Metadata = !string.IsNullOrEmpty(entity.MetadataJson)
                ? System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, object>>(entity.MetadataJson) ?? new()
                : new()
        };
    }
}
