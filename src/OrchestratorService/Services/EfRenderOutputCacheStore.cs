// VL.cog.fingerprint — Innovation 4.2: EF impl of the Cinematic DNA cache.

using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using OrchestratorService.Data;
using SharedLibrary.Intelligence.VideoLab;

namespace OrchestratorService.Services;

public sealed class EfRenderOutputCacheStore : IRenderOutputCacheStore
{
    private readonly PipelineDbContext _db;

    public EfRenderOutputCacheStore(PipelineDbContext db)
        => _db = db ?? throw new ArgumentNullException(nameof(db));

    /// <inheritdoc />
    public async Task SaveAsync(RenderOutputCacheEntry entry, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(entry);
        if (string.IsNullOrWhiteSpace(entry.Fingerprint))
            throw new ArgumentException("fingerprint required.", nameof(entry));

        var existing = await _db.RenderOutputCache
            .FirstOrDefaultAsync(x => x.Fingerprint == entry.Fingerprint, ct)
            .ConfigureAwait(false);

        if (existing is null)
        {
            _db.RenderOutputCache.Add(RenderOutputCacheEntity.FromEntry(entry));
        }
        else
        {
            // Latest successful render wins; preserve HitCount across upserts.
            var preservedHits = existing.HitCount;
            var fresh = RenderOutputCacheEntity.FromEntry(entry);
            existing.SourceJobId      = fresh.SourceJobId;
            existing.ScriptHash       = fresh.ScriptHash;
            existing.Intent           = fresh.Intent;
            existing.DominantMode     = fresh.DominantMode;
            existing.TotalSceneCount  = fresh.TotalSceneCount;
            existing.ActualWallTimeMs = fresh.ActualWallTimeMs;
            existing.CompletedAtUtc   = fresh.CompletedAtUtc;
            existing.HitCount         = preservedHits;
        }

        await _db.SaveChangesAsync(ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<RenderOutputCacheEntry?> GetAsync(string fingerprint, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(fingerprint)) return null;

        var row = await _db.RenderOutputCache
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Fingerprint == fingerprint, ct)
            .ConfigureAwait(false);
        return row?.ToEntry();
    }

    /// <inheritdoc />
    public async Task IncrementHitAsync(string fingerprint, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(fingerprint)) return;

        var row = await _db.RenderOutputCache
            .FirstOrDefaultAsync(x => x.Fingerprint == fingerprint, ct)
            .ConfigureAwait(false);
        if (row is null) return;

        row.HitCount += 1;
        await _db.SaveChangesAsync(ct).ConfigureAwait(false);
    }
}
