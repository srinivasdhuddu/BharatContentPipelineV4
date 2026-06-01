using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using IntelligenceService.Data;
using IntelligenceService.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace IntelligenceService.Services;

/// <summary>BNOS Commit 13 — EF Core implementation of <see cref="IIntentConstraintsRepository"/>.</summary>
public sealed class IntentConstraintsRepository : IIntentConstraintsRepository
{
    private readonly IntelDbContext _db;

    public IntentConstraintsRepository(IntelDbContext db) => _db = db;

    public async Task<IntentConstraintsEntity> AppendAsync(IntentConstraintsEntity entity, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(entity);
        Validate(entity);

        if (entity.Id == Guid.Empty) entity.Id = Guid.NewGuid();
        if (entity.CreatedAt == default) entity.CreatedAt = DateTime.UtcNow;

        _db.IntentConstraints.Add(entity);
        await _db.SaveChangesAsync(ct);
        return entity;
    }

    public async Task<IReadOnlyList<IntentConstraintsEntity>> GetByPlanAsync(Guid narrativePlanId, CancellationToken ct = default)
    {
        return await _db.IntentConstraints
            .AsNoTracking()
            .Where(x => x.NarrativePlanId == narrativePlanId)
            .OrderBy(x => x.CreatedAt)
            .ToListAsync(ct);
    }

    public async Task<IntentConstraintsEntity?> GetLatestByPlanAsync(Guid narrativePlanId, CancellationToken ct = default)
    {
        var rows = await _db.IntentConstraints
            .AsNoTracking()
            .Where(x => x.NarrativePlanId == narrativePlanId)
            .ToListAsync(ct);
        return rows.OrderByDescending(x => x.CreatedAt).FirstOrDefault();
    }

    private static void Validate(IntentConstraintsEntity e)
    {
        if (e.NarrativePlanId == Guid.Empty)
            throw new ArgumentException("NarrativePlanId is required.", nameof(e));
        if (string.IsNullOrWhiteSpace(e.Theme))
            throw new ArgumentException("Theme is required.", nameof(e));
        if (string.IsNullOrWhiteSpace(e.CoreConflict))
            throw new ArgumentException("CoreConflict is required.", nameof(e));
        RequireUnit(e.StakesLevel, nameof(e.StakesLevel));
        RequireUnit(e.Urgency, nameof(e.Urgency));
        RequireUnit(e.EmotionalWeight, nameof(e.EmotionalWeight));
    }

    private static void RequireUnit(double v, string name)
    {
        if (double.IsNaN(v) || v < 0d || v > 1d)
            throw new ArgumentOutOfRangeException(name, v, $"{name} must lie in [0, 1].");
    }
}
