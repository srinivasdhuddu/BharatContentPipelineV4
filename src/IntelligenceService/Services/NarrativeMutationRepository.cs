using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using IntelligenceService.Data;
using IntelligenceService.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace IntelligenceService.Services;

/// <summary>EF Core implementation of <see cref="INarrativeMutationRepository"/>.</summary>
public sealed class NarrativeMutationRepository : INarrativeMutationRepository
{
    private readonly IntelDbContext _db;

    public NarrativeMutationRepository(IntelDbContext db) => _db = db;

    public async Task<NarrativeMutationEntity> AppendAsync(NarrativeMutationEntity entry, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(entry);
        if (entry.NarrativePlanId == Guid.Empty)
            throw new ArgumentException("NarrativePlanId is required.", nameof(entry));
        if (string.IsNullOrWhiteSpace(entry.TriggeringValidatorLabel))
            throw new ArgumentException("TriggeringValidatorLabel is required.", nameof(entry));
        if (string.IsNullOrWhiteSpace(entry.Strategy))
            throw new ArgumentException("Strategy is required.", nameof(entry));
        if (entry.IterationNumber < 0)
            throw new ArgumentOutOfRangeException(nameof(entry), entry.IterationNumber,
                "IterationNumber must be non-negative.");

        if (entry.Id == Guid.Empty) entry.Id = Guid.NewGuid();
        if (entry.CreatedAt == default) entry.CreatedAt = DateTime.UtcNow;

        _db.NarrativeMutations.Add(entry);
        await _db.SaveChangesAsync(ct);
        return entry;
    }

    public async Task<IReadOnlyList<NarrativeMutationEntity>> GetByPlanAsync(Guid narrativePlanId, CancellationToken ct = default)
    {
        return await _db.NarrativeMutations
            .AsNoTracking()
            .Where(m => m.NarrativePlanId == narrativePlanId)
            .OrderBy(m => m.IterationNumber).ThenBy(m => m.CreatedAt)
            .ToListAsync(ct);
    }
}
