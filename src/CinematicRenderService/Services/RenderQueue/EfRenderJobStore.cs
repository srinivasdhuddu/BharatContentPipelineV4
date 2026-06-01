// RQ.8 — EF-backed render job store. Sister of InMemoryRenderJobStore (RQ.3) but durable.
// Uses IDbContextFactory<RqDbContext> so the store can be a singleton (no scope coupling
// to the BackgroundService) and still get a fresh DbContext per call. InsertJobAsync is
// idempotent via the unique index on `Key` — duplicate enqueues by replay-safe operators
// silently no-op (return false) without raising at the controller layer.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CinematicRenderService.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SharedLibrary.Contracts.Render.V1;
using SharedLibrary.Intelligence.Render;
using RqJobStore = SharedLibrary.Intelligence.Render.IRenderJobStore;
using RqJob = SharedLibrary.Contracts.Render.V1.RenderJob;
using RqOutcome = SharedLibrary.Contracts.Render.V1.RenderJobOutcome;

namespace CinematicRenderService.Services.RenderQueue;

public sealed class EfRenderJobStore : RqJobStore
{
    private readonly IDbContextFactory<RqDbContext> _factory;
    private readonly ILogger<EfRenderJobStore> _log;

    public EfRenderJobStore(IDbContextFactory<RqDbContext> factory, ILogger<EfRenderJobStore> log)
    {
        _factory = factory;
        _log = log;
    }

    public async Task<bool> InsertJobAsync(RqJob job, CancellationToken ct = default)
    {
        await using var db = await _factory.CreateDbContextAsync(ct);

        // Pre-check by Key — cheap on the unique index. Race-tolerant: catch DbUpdateException
        // below if a concurrent insert sneaks past the existence query.
        var exists = await db.RenderJobs.AsNoTracking().AnyAsync(r => r.Key == job.Key, ct);
        if (exists) return false;

        db.RenderJobs.Add(new RenderJobRow
        {
            RenderJobId = job.RenderJobId,
            Key = job.Key,
            JobId = job.JobId,
            BatchId = job.BatchId,
            Language = job.Language,
            SceneNumber = job.SceneNumber,
            Mode = (int)job.Mode,
            SceneWorkspacePath = job.SceneWorkspacePath,
            OutputDirectory = job.OutputDirectory,
            AttemptNumber = job.AttemptNumber,
            EnqueuedAtUtc = job.EnqueuedAtUtc,
            CreatedAtUtc = DateTime.UtcNow
        });

        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException ex)
        {
            // Unique-index violation on Key — concurrent insert won the race; idempotent no-op.
            _log.LogDebug(ex, "RQ.8: InsertJobAsync race on Key {Key} — treating as duplicate", job.Key);
            return false;
        }
    }

    public async Task<RqJob?> FindByKeyAsync(string key, CancellationToken ct = default)
    {
        await using var db = await _factory.CreateDbContextAsync(ct);
        var row = await db.RenderJobs.AsNoTracking().FirstOrDefaultAsync(r => r.Key == key, ct);
        return row is null ? null : RowToContract(row);
    }

    public async Task RecordOutcomeAsync(RqOutcome outcome, CancellationToken ct = default)
    {
        await using var db = await _factory.CreateDbContextAsync(ct);
        db.RenderJobOutcomes.Add(new RenderJobOutcomeRow
        {
            RenderJobId = outcome.RenderJobId,
            JobId = outcome.JobId,
            BatchId = outcome.BatchId,
            Key = outcome.Key,
            Status = (int)outcome.Status,
            OutputPath = outcome.OutputPath,
            ErrorReason = outcome.ErrorReason,
            AttemptNumber = outcome.AttemptNumber,
            DurationMs = outcome.DurationMs,
            ResolvedAtUtc = outcome.ResolvedAtUtc
        });
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<RqOutcome>> GetOutcomesForBatchAsync(Guid batchId, CancellationToken ct = default)
    {
        await using var db = await _factory.CreateDbContextAsync(ct);
        var rows = await db.RenderJobOutcomes
            .AsNoTracking()
            .Where(o => o.BatchId == batchId)
            .OrderBy(o => o.Id)
            .ToListAsync(ct);

        return rows.Select(r => new RqOutcome(
            RenderJobId: r.RenderJobId,
            JobId: r.JobId,
            BatchId: r.BatchId,
            Key: r.Key,
            Status: (RenderJobStatus)r.Status,
            OutputPath: r.OutputPath,
            ErrorReason: r.ErrorReason,
            AttemptNumber: r.AttemptNumber,
            DurationMs: r.DurationMs,
            ResolvedAtUtc: r.ResolvedAtUtc)).ToList();
    }

    private static RqJob RowToContract(RenderJobRow r) => new(
        RenderJobId: r.RenderJobId,
        JobId: r.JobId,
        BatchId: r.BatchId,
        Language: r.Language,
        SceneNumber: r.SceneNumber,
        Mode: (RenderMode)r.Mode,
        SceneWorkspacePath: r.SceneWorkspacePath,
        OutputDirectory: r.OutputDirectory,
        AttemptNumber: r.AttemptNumber,
        EnqueuedAtUtc: r.EnqueuedAtUtc);
}
