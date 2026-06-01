using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using IntelligenceService.Data;
using IntelligenceService.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace IntelligenceService.Services;

/// <summary>BNOS Commit 15 — EF Core implementation of <see cref="IMemoryThreadRepository"/>.</summary>
public sealed class MemoryThreadRepository : IMemoryThreadRepository
{
    private readonly IntelDbContext _db;
    public MemoryThreadRepository(IntelDbContext db) => _db = db;

    public async Task<MemoryThreadEntity> AppendAsync(MemoryThreadEntity entity, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(entity);
        Validate(entity);
        Stamp(entity);
        _db.MemoryThreads.Add(entity);
        await _db.SaveChangesAsync(ct);
        return entity;
    }

    public async Task<int> AppendBatchAsync(IReadOnlyList<MemoryThreadEntity> entities, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(entities);
        if (entities.Count == 0) return 0;
        foreach (var e in entities) { ArgumentNullException.ThrowIfNull(e); Validate(e); Stamp(e); }
        _db.MemoryThreads.AddRange(entities);
        return await _db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<MemoryThreadEntity>> GetByPlanAsync(Guid planId, CancellationToken ct = default) =>
        await _db.MemoryThreads.AsNoTracking()
            .Where(x => x.NarrativePlanId == planId)
            .OrderBy(x => x.SetupTimeSeconds).ToListAsync(ct);

    public async Task<IReadOnlyList<MemoryThreadEntity>> GetByJobAsync(Guid jobId, CancellationToken ct = default) =>
        await _db.MemoryThreads.AsNoTracking()
            .Where(x => x.JobId == jobId)
            .OrderBy(x => x.SetupTimeSeconds).ToListAsync(ct);

    private static void Stamp(MemoryThreadEntity e)
    {
        if (e.Id == Guid.Empty) e.Id = Guid.NewGuid();
        if (e.CreatedAt == default) e.CreatedAt = DateTime.UtcNow;
    }

    private static void Validate(MemoryThreadEntity e)
    {
        if (e.NarrativePlanId == Guid.Empty)
            throw new ArgumentException("NarrativePlanId is required.", nameof(e));
        if (string.IsNullOrWhiteSpace(e.Name))
            throw new ArgumentException("Name is required.", nameof(e));
        if (string.IsNullOrWhiteSpace(e.SetupNodeId))
            throw new ArgumentException("SetupNodeId is required.", nameof(e));
        if (e.SetupTimeSeconds < 0)
            throw new ArgumentOutOfRangeException(nameof(e), e.SetupTimeSeconds, "SetupTimeSeconds must be non-negative.");
        if (e.ExpectedPayoffWindowSeconds is int w && w <= 0)
            throw new ArgumentOutOfRangeException(nameof(e), w, "ExpectedPayoffWindowSeconds must be positive when set.");
        if (e.Status < 0 || e.Status > 2)
            throw new ArgumentOutOfRangeException(nameof(e), e.Status, "Status must be 0/1/2 (Open/Resolved/Abandoned).");
    }
}
