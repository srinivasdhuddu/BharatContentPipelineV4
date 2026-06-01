// BL.10 — Durable side-channel audit for Blender jobs.
//
// Goal: survive a `cinematic-render` pod restart mid-job.  The in-process
// BlenderJobCompletionRegistry holds TCS state that dies on restart; this
// audit store records each Submit→Complete/Fail transition to SQL so
// BlenderJobRecoveryHostedService can re-publish the pending commands on
// the new pod's startup.  The recovery path does NOT register a new TCS —
// the original awaiter is gone — it just re-publishes the canonical command;
// when completion arrives, the orphan-tolerant handler updates the audit row
// (terminal Status flip) without exception.
//
// Three impls:
//   - NullBlenderJobAuditStore — no-op; cold-start default when no DB configured.
//   - InMemoryBlenderJobAuditStore — process-local; for tests + in-memory dev.
//   - EfBlenderJobAuditStore — SQL Server-backed via BlDbContext.

using System.Collections.Concurrent;
using System.Text.Json;
using CinematicRenderService.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SharedLibrary.RenderEngines.Blender;

namespace CinematicRenderService.Services.Blender;

public interface IBlenderJobAuditStore
{
    /// <summary>Record that a Blender job has been submitted; status = Pending.</summary>
    Task RecordPendingAsync(BlenderJobSpec spec, CancellationToken ct);

    /// <summary>Mark an existing pending row as Completed.  No-op if row doesn't exist.</summary>
    Task RecordCompletedAsync(Guid jobId, int? sceneNumber, BlenderJobCompleted result, CancellationToken ct);

    /// <summary>Mark an existing pending row as Failed.  No-op if row doesn't exist.</summary>
    Task RecordFailedAsync(Guid jobId, int? sceneNumber, string reason, string category, bool retryable, CancellationToken ct);

    /// <summary>Pending rows whose specs the recovery service should re-publish.</summary>
    Task<IReadOnlyList<BlenderJobSpec>> ListPendingAsync(CancellationToken ct);
}

/// <summary>No-op default — used when no DB is configured (tests + dev cold-start).</summary>
public sealed class NullBlenderJobAuditStore : IBlenderJobAuditStore
{
    public Task RecordPendingAsync(BlenderJobSpec spec, CancellationToken ct) => Task.CompletedTask;
    public Task RecordCompletedAsync(Guid jobId, int? sceneNumber, BlenderJobCompleted result, CancellationToken ct) => Task.CompletedTask;
    public Task RecordFailedAsync(Guid jobId, int? sceneNumber, string reason, string category, bool retryable, CancellationToken ct) => Task.CompletedTask;
    public Task<IReadOnlyList<BlenderJobSpec>> ListPendingAsync(CancellationToken ct)
        => Task.FromResult<IReadOnlyList<BlenderJobSpec>>(Array.Empty<BlenderJobSpec>());
}

/// <summary>Process-local audit store — survives nothing, but exercises the contract for tests.</summary>
public sealed class InMemoryBlenderJobAuditStore : IBlenderJobAuditStore
{
    private readonly record struct Key(Guid JobId, int? SceneNumber);

    private sealed class Row
    {
        public required string Status;
        public required BlenderJobSpec Spec;
    }

    private readonly ConcurrentDictionary<Key, Row> _rows = new();

    public Task RecordPendingAsync(BlenderJobSpec spec, CancellationToken ct)
    {
        var key = new Key(spec.JobId, spec.SceneNumber);
        _rows[key] = new Row { Status = "Pending", Spec = spec };
        return Task.CompletedTask;
    }

    public Task RecordCompletedAsync(Guid jobId, int? sceneNumber, BlenderJobCompleted result, CancellationToken ct)
    {
        if (_rows.TryGetValue(new Key(jobId, sceneNumber), out var row))
            row.Status = "Completed";
        return Task.CompletedTask;
    }

    public Task RecordFailedAsync(Guid jobId, int? sceneNumber, string reason, string category, bool retryable, CancellationToken ct)
    {
        if (_rows.TryGetValue(new Key(jobId, sceneNumber), out var row))
            row.Status = "Failed";
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<BlenderJobSpec>> ListPendingAsync(CancellationToken ct)
    {
        IReadOnlyList<BlenderJobSpec> snap = _rows.Values
            .Where(r => r.Status == "Pending")
            .Select(r => r.Spec)
            .ToArray();
        return Task.FromResult(snap);
    }
}

/// <summary>
/// EF-backed audit store — singleton, scope-safe via IDbContextFactory.
/// Sister of EfRenderJobStore.  Idempotent on duplicate Pending writes
/// (treats them as a recovery replay rather than throwing on the unique key).
/// </summary>
public sealed class EfBlenderJobAuditStore : IBlenderJobAuditStore
{
    private readonly IDbContextFactory<BlDbContext> _factory;
    private readonly ILogger<EfBlenderJobAuditStore> _log;

    public EfBlenderJobAuditStore(IDbContextFactory<BlDbContext> factory, ILogger<EfBlenderJobAuditStore> log)
    {
        _factory = factory;
        _log = log;
    }

    public async Task RecordPendingAsync(BlenderJobSpec spec, CancellationToken ct)
    {
        await using var db = await _factory.CreateDbContextAsync(ct);

        var existing = await db.BlenderJobs
            .FirstOrDefaultAsync(r => r.JobId == spec.JobId && r.SceneNumber == spec.SceneNumber, ct);
        if (existing is not null)
        {
            _log.LogDebug("BlenderJobAudit pending replay (idempotent). JobId={JobId} Scene={Scene}", spec.JobId, spec.SceneNumber);
            return;
        }

        db.BlenderJobs.Add(new BlenderJobRow
        {
            RowId = Guid.NewGuid(),
            JobId = spec.JobId,
            SceneNumber = spec.SceneNumber,
            Status = "Pending",
            SpecJson = JsonSerializer.Serialize(spec),
            EnqueuedAtUtc = DateTime.UtcNow,
        });
        await db.SaveChangesAsync(ct);
    }

    public async Task RecordCompletedAsync(Guid jobId, int? sceneNumber, BlenderJobCompleted result, CancellationToken ct)
    {
        await using var db = await _factory.CreateDbContextAsync(ct);
        var row = await db.BlenderJobs.FirstOrDefaultAsync(r => r.JobId == jobId && r.SceneNumber == sceneNumber, ct);
        if (row is null) { _log.LogWarning("BlenderJobAudit Completed for unknown row. JobId={JobId} Scene={Scene}", jobId, sceneNumber); return; }
        row.Status = "Completed";
        row.OutputMp4Path = result.OutputMp4Path;
        row.ActualDuration = result.ActualDuration;
        row.ActualCostUsd = result.ActualCostUsd;
        row.CompletedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
    }

    public async Task RecordFailedAsync(Guid jobId, int? sceneNumber, string reason, string category, bool retryable, CancellationToken ct)
    {
        await using var db = await _factory.CreateDbContextAsync(ct);
        var row = await db.BlenderJobs.FirstOrDefaultAsync(r => r.JobId == jobId && r.SceneNumber == sceneNumber, ct);
        if (row is null) { _log.LogWarning("BlenderJobAudit Failed for unknown row. JobId={JobId} Scene={Scene}", jobId, sceneNumber); return; }
        row.Status = "Failed";
        row.FailureReason = reason;
        row.FailureCategory = category;
        row.Retryable = retryable;
        row.CompletedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<BlenderJobSpec>> ListPendingAsync(CancellationToken ct)
    {
        await using var db = await _factory.CreateDbContextAsync(ct);
        var rows = await db.BlenderJobs
            .Where(r => r.Status == "Pending")
            .Select(r => r.SpecJson)
            .ToListAsync(ct);

        var result = new List<BlenderJobSpec>(rows.Count);
        foreach (var json in rows)
        {
            var spec = JsonSerializer.Deserialize<BlenderJobSpec>(json);
            if (spec is not null) result.Add(spec);
        }
        return result;
    }
}
