// VL.cog.feedback — Phase H: EF Core implementation of IJobOutcomeStore.
//
// Wraps PipelineDbContext.JobOutcomes with the same contract as
// InMemoryJobOutcomeStore, plus a process-local cache of the most-recent
// projected priors so the cognitive plane's hot path never touches SQL.
//
// Design:
//   • Scoped service — takes PipelineDbContext via constructor (matches the
//     existing pattern for ContentPipelineOrchestrator et al). The cache
//     itself lives on a singleton companion (JobOutcomePriorsCache) injected
//     here, so re-creating the store per scope doesn't drop the cache.
//   • AppendAsync UPSERTs by JobId — re-deliveries (RabbitMQ at-least-once)
//     overwrite the latest entry, matching InMemoryJobOutcomeStore.
//   • RefreshCacheAsync is the only writer of the cache field. Readers see
//     the snapshot via Volatile.Read.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using OrchestratorService.Data;
using SharedLibrary.Intelligence.VideoLab;

namespace OrchestratorService.Services;

/// <summary>
/// Singleton holder of the latest projected priors. Lives outside the EF
/// scope so the per-request <see cref="EfJobOutcomeStore"/> still sees
/// fresh data after the refresher updates it.
/// </summary>
public sealed class JobOutcomePriorsCache
{
    private RenderOutcomePriors _value = InMemoryJobOutcomeStore.NeutralColdStart();
    public RenderOutcomePriors Get() => Volatile.Read(ref _value);
    public void Set(RenderOutcomePriors fresh) => Volatile.Write(ref _value, fresh);
}

/// <summary>
/// Production <see cref="IJobOutcomeStore"/> backed by <see cref="PipelineDbContext"/>.
/// </summary>
public sealed class EfJobOutcomeStore : IJobOutcomeStore
{
    private readonly PipelineDbContext _db;
    private readonly JobOutcomePriorsCache _cache;

    public EfJobOutcomeStore(PipelineDbContext db, JobOutcomePriorsCache cache)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _cache = cache ?? throw new ArgumentNullException(nameof(cache));
    }

    /// <inheritdoc />
    public async Task AppendAsync(JobOutcomeRecord record, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(record);

        // UPSERT by JobId (idempotent on re-delivery).
        var existing = await _db.JobOutcomes
            .FirstOrDefaultAsync(x => x.JobId == record.JobId, ct)
            .ConfigureAwait(false);

        if (existing is null)
        {
            _db.JobOutcomes.Add(JobOutcomeEntity.FromRecord(record));
        }
        else
        {
            // Overwrite in place — preserves the row identity for downstream FKs / audit.
            var fresh = JobOutcomeEntity.FromRecord(record);
            existing.Intent             = fresh.Intent;
            existing.FinalStage         = fresh.FinalStage;
            existing.Succeeded          = fresh.Succeeded;
            existing.PredictedEtaMs     = fresh.PredictedEtaMs;
            existing.ActualWallTimeMs   = fresh.ActualWallTimeMs;
            existing.TotalSceneCount    = fresh.TotalSceneCount;
            existing.BlenderSceneCount  = fresh.BlenderSceneCount;
            existing.FallbackSceneCount = fresh.FallbackSceneCount;
            existing.ReuseCount         = fresh.ReuseCount;
            existing.RegenerateCount    = fresh.RegenerateCount;
            existing.TotalAssetSlots    = fresh.TotalAssetSlots;
            existing.EnginesUsed        = fresh.EnginesUsed;
            existing.EnginesFailed      = fresh.EnginesFailed;
            existing.CompletedAtUtc     = fresh.CompletedAtUtc;
        }

        await _db.SaveChangesAsync(ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<JobOutcomeRecord>> LoadRecentAsync(
        TimeSpan lookback,
        DateTimeOffset asOfUtc,
        CancellationToken ct = default)
    {
        var cutoff = asOfUtc - lookback;
        var rows = await _db.JobOutcomes
            .AsNoTracking()
            .Where(x => x.CompletedAtUtc >= cutoff)
            .OrderBy(x => x.CompletedAtUtc)
            .ToListAsync(ct)
            .ConfigureAwait(false);
        return rows.Select(r => r.ToRecord()).ToArray();
    }

    /// <inheritdoc />
    public RenderOutcomePriors GetCachedPriors() => _cache.Get();

    /// <inheritdoc />
    public async Task RefreshCacheAsync(
        TimeSpan lookback,
        DateTimeOffset asOfUtc,
        CancellationToken ct = default)
    {
        var records = await LoadRecentAsync(lookback, asOfUtc, ct).ConfigureAwait(false);
        var fresh = RenderOutcomeJournal.Project(records, asOfUtc, lookback);
        _cache.Set(fresh);
    }
}
