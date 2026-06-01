using Microsoft.EntityFrameworkCore;
using OrchestratorService.Data;
using SharedLibrary.Enums;
using SharedLibrary.Intelligence.Determinism.V1;
using SharedLibrary.Interfaces;
using SharedLibrary.Models.Database;

namespace OrchestratorService.Services;

/// <summary>
/// Cost tracking service implementation - tracks costs per language and per stage.
/// </summary>
/// <remarks>
/// Phase V.2-B determinism migration: <c>UpdatedAt</c> stamps are now
/// sourced from an injected <see cref="IDeterministicClock"/> instead of
/// a direct <c>DateTime.UtcNow</c> read. The clock parameter is optional
/// and defaults to <see cref="SystemClock"/> to keep backward-compat
/// with existing DI registrations and test call-sites.
/// </remarks>
public class CostTrackingService : ICostTrackingService
{
    private readonly PipelineDbContext _db;
    private readonly ILogger<CostTrackingService> _logger;
    private readonly IDeterministicClock _clock;

    public CostTrackingService(
        PipelineDbContext db,
        ILogger<CostTrackingService> logger,
        IDeterministicClock? clock = null)
    {
        _db     = db;
        _logger = logger;
        _clock  = clock ?? new SystemClock();
    }

    public async Task RecordCostAsync(CostEntry entry, CancellationToken ct = default)
    {
        // Get or create cost tracking entity
        var costEntity = await _db.CostTracking
            .FirstOrDefaultAsync(c => c.LanguageJobId == entry.LanguageJobId, ct);

        if (costEntity == null)
        {
            costEntity = new CostTrackingEntity
            {
                LanguageJobId = entry.LanguageJobId
            };
            _db.CostTracking.Add(costEntity);
        }

        // Update appropriate cost category
        switch (entry.Category)
        {
            case CostCategory.Script:
                costEntity.ScriptCostUsd += entry.AmountUsd;
                break;
            case CostCategory.Translation:
                costEntity.TranslationCostUsd += entry.AmountUsd;
                break;
            case CostCategory.Voice:
                costEntity.VoiceCostUsd += entry.AmountUsd;
                break;
            case CostCategory.Video:
                costEntity.VideoCostUsd += entry.AmountUsd;
                break;
            case CostCategory.Storage:
                costEntity.StorageCostUsd += entry.AmountUsd;
                break;
            default:
                costEntity.OtherCostUsd += entry.AmountUsd;
                break;
        }

        // Track retry costs separately
        if (entry.IsRetry)
        {
            costEntity.RetryCostUsd += entry.AmountUsd;
        }

        // Update totals
        costEntity.TotalActualUsd = costEntity.ScriptCostUsd + costEntity.TranslationCostUsd +
                                    costEntity.VoiceCostUsd + costEntity.VideoCostUsd +
                                    costEntity.StorageCostUsd + costEntity.OtherCostUsd;
        costEntity.UpdatedAt = _clock.UtcNow.UtcDateTime;

        await _db.SaveChangesAsync(ct);

        _logger.LogDebug(
            "Recorded cost. LanguageJobId={LanguageJobId}, Category={Category}, Amount={Amount}",
            entry.LanguageJobId, entry.Category, entry.AmountUsd);
    }

    public async Task<JobCostSummary> GetJobCostSummaryAsync(Guid jobId, CancellationToken ct = default)
    {
        var languageJobs = await _db.LanguageJobs
            .Where(lj => lj.JobId == jobId)
            .Include(lj => lj.CostEntries)
            .ToListAsync(ct);

        var costEntities = await _db.CostTracking
            .Where(c => languageJobs.Select(lj => lj.Id).Contains(c.LanguageJobId))
            .ToListAsync(ct);

        var summary = new JobCostSummary
        {
            JobId = jobId,
            ScriptCostUsd = costEntities.Sum(c => c.ScriptCostUsd),
            TranslationCostUsd = costEntities.Sum(c => c.TranslationCostUsd),
            VoiceCostUsd = costEntities.Sum(c => c.VoiceCostUsd),
            VideoCostUsd = costEntities.Sum(c => c.VideoCostUsd),
            StorageCostUsd = costEntities.Sum(c => c.StorageCostUsd),
            RetryCostUsd = costEntities.Sum(c => c.RetryCostUsd),
            OtherCostUsd = costEntities.Sum(c => c.OtherCostUsd)
        };

        summary.TotalCostUsd = summary.ScriptCostUsd + summary.TranslationCostUsd +
                              summary.VoiceCostUsd + summary.VideoCostUsd +
                              summary.StorageCostUsd + summary.OtherCostUsd;

        // Cost by language
        foreach (var lj in languageJobs)
        {
            var langCost = costEntities.FirstOrDefault(c => c.LanguageJobId == lj.Id);
            if (langCost != null)
            {
                summary.CostByLanguage[lj.Language] = langCost.TotalActualUsd;
            }
        }

        // Cost by stage
        summary.CostByStage[PipelineStage.Script] = summary.ScriptCostUsd;
        summary.CostByStage[PipelineStage.Translation] = summary.TranslationCostUsd;
        summary.CostByStage[PipelineStage.Voice] = summary.VoiceCostUsd;
        summary.CostByStage[PipelineStage.Video] = summary.VideoCostUsd;

        return summary;
    }

    public async Task<LanguageCostSummary> GetLanguageCostSummaryAsync(Guid languageJobId, CancellationToken ct = default)
    {
        var languageJob = await _db.LanguageJobs
            .FirstOrDefaultAsync(lj => lj.Id == languageJobId, ct);

        var costEntity = await _db.CostTracking
            .FirstOrDefaultAsync(c => c.LanguageJobId == languageJobId, ct);

        var summary = new LanguageCostSummary
        {
            LanguageJobId = languageJobId,
            Language = languageJob?.Language ?? Language.English
        };

        if (costEntity != null)
        {
            summary.TranslationCostUsd = costEntity.TranslationCostUsd;
            summary.VoiceCostUsd = costEntity.VoiceCostUsd;
            summary.VideoCostUsd = costEntity.VideoCostUsd;
            summary.RetryCostUsd = costEntity.RetryCostUsd;
            summary.TotalCostUsd = costEntity.TotalActualUsd;

            summary.CostByStage[PipelineStage.Translation] = costEntity.TranslationCostUsd;
            summary.CostByStage[PipelineStage.Voice] = costEntity.VoiceCostUsd;
            summary.CostByStage[PipelineStage.Video] = costEntity.VideoCostUsd;
        }

        return summary;
    }
}
