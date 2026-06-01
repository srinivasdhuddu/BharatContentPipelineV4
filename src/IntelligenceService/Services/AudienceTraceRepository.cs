using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using IntelligenceService.Data;
using IntelligenceService.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace IntelligenceService.Services;

/// <summary>BNOS Commit 14 — EF Core implementation of <see cref="IAudienceTraceRepository"/>.</summary>
public sealed class AudienceTraceRepository : IAudienceTraceRepository
{
    private readonly IntelDbContext _db;

    public AudienceTraceRepository(IntelDbContext db) => _db = db;

    public async Task<AudienceTraceEntity> AppendAsync(AudienceTraceEntity entity, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(entity);
        Validate(entity);

        Stamp(entity);
        _db.AudienceTraces.Add(entity);
        await _db.SaveChangesAsync(ct);
        return entity;
    }

    public async Task<int> AppendBatchAsync(IReadOnlyList<AudienceTraceEntity> entities, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(entities);
        if (entities.Count == 0) return 0;

        foreach (var e in entities)
        {
            ArgumentNullException.ThrowIfNull(e);
            Validate(e);
            Stamp(e);
        }
        _db.AudienceTraces.AddRange(entities);
        return await _db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<AudienceTraceEntity>> GetByPlanAsync(Guid narrativePlanId, CancellationToken ct = default)
    {
        return await _db.AudienceTraces
            .AsNoTracking()
            .Where(x => x.NarrativePlanId == narrativePlanId)
            .OrderBy(x => x.StepIndex)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<AudienceTraceEntity>> GetByJobAsync(Guid jobId, CancellationToken ct = default)
    {
        return await _db.AudienceTraces
            .AsNoTracking()
            .Where(x => x.JobId == jobId)
            .OrderBy(x => x.StepIndex)
            .ToListAsync(ct);
    }

    private static void Stamp(AudienceTraceEntity e)
    {
        if (e.Id == Guid.Empty) e.Id = Guid.NewGuid();
        if (e.CreatedAt == default) e.CreatedAt = DateTime.UtcNow;
        if (string.IsNullOrWhiteSpace(e.SimulatorName))
            e.SimulatorName = "deterministic-audience-v1";
    }

    private static void Validate(AudienceTraceEntity e)
    {
        if (e.NarrativePlanId == Guid.Empty)
            throw new ArgumentException("NarrativePlanId is required.", nameof(e));
        if (e.StepIndex < 0)
            throw new ArgumentOutOfRangeException(nameof(e), e.StepIndex, "StepIndex must be non-negative.");
        if (e.CurrentTimeSeconds < 0)
            throw new ArgumentOutOfRangeException(nameof(e), e.CurrentTimeSeconds, "CurrentTimeSeconds must be non-negative.");
        RequireUnit(e.Engagement,         nameof(e.Engagement));
        RequireUnit(e.EmotionalResonance, nameof(e.EmotionalResonance));
        RequireUnit(e.CognitiveLoad,      nameof(e.CognitiveLoad));
        RequireUnit(e.Fatigue,            nameof(e.Fatigue));
    }

    private static void RequireUnit(double v, string name)
    {
        if (double.IsNaN(v) || v < 0d || v > 1d)
            throw new ArgumentOutOfRangeException(name, v, $"{name} must lie in [0, 1].");
    }
}
