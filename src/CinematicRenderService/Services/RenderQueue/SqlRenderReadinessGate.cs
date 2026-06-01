// RQ.8 — SQL-backed render readiness gate. Sister of InProcessRenderReadinessGate (RQ.4)
// but durable across pod restarts. The Fired flag lives in `rq.RenderBatchOutbox` and is
// flipped via an atomic `UPDATE WHERE Fired = 0` — exactly-once semantics survive even if
// two worker pods see the final outcome simultaneously.
//
// Lifecycle:
//   RegisterBatchAsync — upsert outbox row with Fired = 0 (idempotent on retry).
//   RecordOutcomeAsync — inspect outcomes by BatchId; if all resolved (Done|Failed) and
//     no DeadLettered, attempt the atomic Fired flip; if winning the race, build event;
//     if losing or any DeadLettered, return null.
//
// The store and the gate share the same DbContext factory but operate on disjoint tables
// (gate touches outbox + reads outcomes; store writes outcomes). No transaction-scope
// coupling required — the atomic UPDATE is the synchronisation primitive.
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CinematicRenderService.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SharedLibrary.Contracts.Render.V1;
using SharedLibrary.Intelligence.Render;

namespace CinematicRenderService.Services.RenderQueue;

public sealed class SqlRenderReadinessGate : IRenderReadinessGate
{
    private readonly IDbContextFactory<RqDbContext> _factory;
    private readonly ILogger<SqlRenderReadinessGate> _log;

    public SqlRenderReadinessGate(IDbContextFactory<RqDbContext> factory, ILogger<SqlRenderReadinessGate> log)
    {
        _factory = factory;
        _log = log;
    }

    public async Task RegisterBatchAsync(RenderBatch batch, CancellationToken ct = default)
    {
        await using var db = await _factory.CreateDbContextAsync(ct);
        var existing = await db.RenderBatchOutbox.FirstOrDefaultAsync(o => o.BatchId == batch.BatchId, ct);
        if (existing is not null)
        {
            // Idempotent — duplicate registration on retry path is a no-op.
            return;
        }

        db.RenderBatchOutbox.Add(new RenderBatchOutboxRow
        {
            BatchId = batch.BatchId,
            JobId = batch.JobId,
            TotalJobs = batch.TotalJobs,
            TotalScenes = batch.TotalScenes,
            LanguagesCsv = string.Join(',', batch.Languages),
            StartedAtUtc = batch.StartedAtUtc,
            Fired = false,
            FiredAtUtc = null
        });
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex)
        {
            // Concurrent registration — accept and move on (the row exists, that's all we need).
            _log.LogDebug(ex, "RQ.8: RegisterBatchAsync race on BatchId {BatchId} — treating as already registered", batch.BatchId);
        }
    }

    public async Task<RenderReadyEvent?> RecordOutcomeAsync(RenderJobOutcome outcome, CancellationToken ct = default)
    {
        // DeadLettered short-circuits — the worker is responsible for publishing
        // RenderBatchFailedEvent (same contract as the in-process gate).
        if (outcome.Status == RenderJobStatus.DeadLettered)
            return null;

        await using var db = await _factory.CreateDbContextAsync(ct);

        var outbox = await db.RenderBatchOutbox.AsNoTracking().FirstOrDefaultAsync(o => o.BatchId == outcome.BatchId, ct);
        if (outbox is null) return null;             // unknown batch — no-op
        if (outbox.Fired) return null;               // already fired — exactly-once latch via DB read

        // Count distinct resolved jobs for this batch. We dedupe by Key because the outcomes
        // table is append-only and a retried scene appears as multiple rows.
        var resolvedKeys = await db.RenderJobOutcomes
            .AsNoTracking()
            .Where(o => o.BatchId == outcome.BatchId)
            .Select(o => o.Key)
            .Distinct()
            .ToListAsync(ct);

        if (resolvedKeys.Count < outbox.TotalJobs) return null;

        // All jobs resolved — attempt the atomic Fired flip.
        var firedAt = DateTime.UtcNow;
        var rowsAffected = await db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE [rq].[RenderBatchOutbox] SET [Fired] = 1, [FiredAtUtc] = {firedAt} WHERE [BatchId] = {outcome.BatchId} AND [Fired] = 0",
            ct);

        if (rowsAffected == 0)
        {
            // Lost the race — another worker pod fired the event for this batch.
            return null;
        }

        // We won — compute Successful / Failed by reading the latest status per Key.
        var latestPerKey = await db.RenderJobOutcomes
            .AsNoTracking()
            .Where(o => o.BatchId == outcome.BatchId)
            .GroupBy(o => o.Key)
            .Select(g => g.OrderByDescending(o => o.Id).First().Status)
            .ToListAsync(ct);

        var successful = latestPerKey.Count(s => s == (int)RenderJobStatus.Done);
        var failed = latestPerKey.Count(s => s == (int)RenderJobStatus.Failed);

        return new RenderReadyEvent(
            JobId: outbox.JobId,
            BatchId: outbox.BatchId,
            TotalJobs: outbox.TotalJobs,
            SuccessfulJobs: successful,
            FailedJobs: failed,
            ReadyAtUtc: firedAt);
    }
}
