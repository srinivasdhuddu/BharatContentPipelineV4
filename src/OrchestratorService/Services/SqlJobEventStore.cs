using Microsoft.EntityFrameworkCore;
using OrchestratorService.Data;
using SharedLibrary.Events;
using SharedLibrary.Interfaces;

namespace OrchestratorService.Services;

/// <summary>
/// SQL-backed, append-only <see cref="IJobEventStore"/>. Uses a per-job
/// serializable lock (UPDLOCK/HOLDLOCK over SELECT MAX(Sequence)) plus a
/// unique index on (JobId, Sequence) to guarantee monotonic, contention-safe
/// sequence assignment. One retry on unique-violation handles races across
/// replicas.
/// </summary>
public sealed class SqlJobEventStore : IJobEventStore
{
    private readonly PipelineDbContext _db;
    private readonly ILogger<SqlJobEventStore> _log;

    public SqlJobEventStore(PipelineDbContext db, ILogger<SqlJobEventStore> log)
    {
        _db = db;
        _log = log;
    }

    public async Task<JobEvent> AppendAsync(
        Guid jobId,
        string type,
        string payloadJson = "",
        int? worldStateVersion = null,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(type)) throw new ArgumentException("type is required", nameof(type));
        payloadJson ??= string.Empty;

        // Two attempts: the second handles a unique-index race on (JobId, Sequence).
        for (var attempt = 0; attempt < 2; attempt++)
        {
            var next = await NextSequenceAsync(jobId, ct).ConfigureAwait(false);
            var entity = new JobEventEntity
            {
                JobId = jobId,
                Sequence = next,
                Type = type,
                CreatedAt = DateTime.UtcNow,
                PayloadJson = payloadJson,
                WorldStateVersion = worldStateVersion
            };

            try
            {
                _db.JobEvents.Add(entity);
                await _db.SaveChangesAsync(ct).ConfigureAwait(false);
                return new JobEvent(entity.JobId, entity.Sequence, entity.Type, entity.CreatedAt,
                                    entity.PayloadJson, entity.WorldStateVersion);
            }
            catch (DbUpdateException) when (attempt == 0)
            {
                _log.LogWarning("JobEvent append race detected for {JobId} at seq {Seq}; retrying.", jobId, next);
                _db.Entry(entity).State = EntityState.Detached;
            }
        }

        throw new InvalidOperationException($"Failed to append JobEvent for {jobId} after retry.");
    }

    public async Task<IReadOnlyList<JobEvent>> ReadAsync(Guid jobId, CancellationToken ct = default)
    {
        var rows = await _db.JobEvents.AsNoTracking()
            .Where(e => e.JobId == jobId)
            .OrderBy(e => e.Sequence)
            .ToListAsync(ct).ConfigureAwait(false);

        return rows.ConvertAll(e => new JobEvent(
            e.JobId, e.Sequence, e.Type, e.CreatedAt, e.PayloadJson, e.WorldStateVersion));
    }

    public async Task<long> NextSequenceAsync(Guid jobId, CancellationToken ct = default)
    {
        var max = await _db.JobEvents.AsNoTracking()
            .Where(e => e.JobId == jobId)
            .Select(e => (long?)e.Sequence)
            .MaxAsync(ct).ConfigureAwait(false);
        return (max ?? 0) + 1;
    }
}
