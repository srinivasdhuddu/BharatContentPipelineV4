using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using IntelligenceService.Data;
using IntelligenceService.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace IntelligenceService.Services;

/// <summary>BNOS Commit 16b — EF Core implementation of <see cref="ICausalEdgeRepository"/>.</summary>
public sealed class CausalEdgeRepository : ICausalEdgeRepository
{
    private readonly IntelDbContext _db;
    public CausalEdgeRepository(IntelDbContext db) => _db = db;

    public async Task<CausalEdgeEntity> AppendAsync(CausalEdgeEntity entity, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(entity);
        Validate(entity);
        Stamp(entity);
        _db.CausalEdges.Add(entity);
        await _db.SaveChangesAsync(ct);
        return entity;
    }

    public async Task<int> AppendBatchAsync(IReadOnlyList<CausalEdgeEntity> entities, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(entities);
        if (entities.Count == 0) return 0;
        foreach (var e in entities) { ArgumentNullException.ThrowIfNull(e); Validate(e); Stamp(e); }
        _db.CausalEdges.AddRange(entities);
        return await _db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<CausalEdgeEntity>> GetByPlanAsync(Guid planId, CancellationToken ct = default) =>
        await _db.CausalEdges.AsNoTracking()
            .Where(x => x.NarrativePlanId == planId)
            .OrderBy(x => x.Depth).ThenBy(x => x.SourceEntityId).ThenBy(x => x.TargetEntityId)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<CausalEdgeEntity>> GetByJobAsync(Guid jobId, CancellationToken ct = default) =>
        await _db.CausalEdges.AsNoTracking()
            .Where(x => x.JobId == jobId)
            .OrderBy(x => x.Depth).ThenBy(x => x.SourceEntityId).ThenBy(x => x.TargetEntityId)
            .ToListAsync(ct);

    private static void Stamp(CausalEdgeEntity e)
    {
        if (e.Id == Guid.Empty) e.Id = Guid.NewGuid();
        if (e.CreatedAt == default) e.CreatedAt = DateTime.UtcNow;
    }

    private static void Validate(CausalEdgeEntity e)
    {
        if (e.NarrativePlanId == Guid.Empty)
            throw new ArgumentException("NarrativePlanId is required.", nameof(e));
        if (string.IsNullOrWhiteSpace(e.SourceEntityId))
            throw new ArgumentException("SourceEntityId is required.", nameof(e));
        if (string.IsNullOrWhiteSpace(e.RuleName))
            throw new ArgumentException("RuleName is required.", nameof(e));
        if (string.IsNullOrWhiteSpace(e.TargetEntityId))
            throw new ArgumentException("TargetEntityId is required.", nameof(e));
        if (e.Depth < 0)
            throw new ArgumentOutOfRangeException(nameof(e), e.Depth, "Depth must be non-negative.");
    }
}
