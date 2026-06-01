// VL.cog.savings.ef — Innovation 4.6: EF-backed savings telemetry impl.
//
// One round-trip materialisation: pulls the RenderOutputCache rows once,
// then computes total / per-intent / top-N in memory. The cache table is
// expected to stay small (one row per unique creative-DNA fingerprint —
// typical channel = a few thousand entries even after years).
//
// Phase V.2-A migration (pilot for the 174-file determinism sweep):
// `ComputedAtUtc` is now sourced from an injected IDeterministicClock
// instead of a direct DateTimeOffset.UtcNow read. Backward-compatible:
// the clock parameter is optional and defaults to SystemClock so existing
// DI registrations and `new EfRenderSavingsTelemetry(db)` test call-sites
// remain green. Production DI registers IDeterministicClock → SystemClock
// as a singleton in OrchestratorService/Program.cs.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using OrchestratorService.Data;
using SharedLibrary.Intelligence.Determinism.V1;

namespace OrchestratorService.Services;

public sealed class EfRenderSavingsTelemetry : IRenderSavingsTelemetry
{
    private readonly PipelineDbContext _db;
    private readonly IDeterministicClock _clock;

    public EfRenderSavingsTelemetry(PipelineDbContext db, IDeterministicClock? clock = null)
    {
        _db    = db ?? throw new ArgumentNullException(nameof(db));
        _clock = clock ?? new SystemClock();
    }

    public async Task<RenderSavingsSummary> GetSummaryAsync(int topN = 10, CancellationToken ct = default)
    {
        var clampedTopN = Math.Max(1, Math.Min(topN, 100));
        var nowUtc = _clock.UtcNow;

        var rows = await _db.RenderOutputCache.AsNoTracking().ToListAsync(ct);
        if (rows.Count == 0)
            return RenderSavingsSummary.Empty(nowUtc);

        var totalEntries = rows.Count;
        var totalHits = rows.Sum(r => r.HitCount);
        var totalSavingsMs = rows.Sum(r => r.ActualWallTimeMs * (long)r.HitCount);

        var topReused = rows
            .Where(r => r.HitCount > 0)
            .OrderByDescending(r => r.ActualWallTimeMs * (long)r.HitCount)
            .ThenByDescending(r => r.HitCount)
            .Take(clampedTopN)
            .Select(r => new TopReusedFingerprint(
                Fingerprint:        r.Fingerprint,
                SourceJobId:        r.SourceJobId,
                Intent:             r.Intent,
                HitCount:           r.HitCount,
                ActualWallTimeMs:   r.ActualWallTimeMs,
                EstimatedSavingsMs: r.ActualWallTimeMs * (long)r.HitCount,
                CompletedAtUtc:     r.CompletedAtUtc))
            .ToList();

        var byIntent = rows
            .GroupBy(r => r.Intent)
            .Select(g => new IntentSavingsBreakdown(
                Intent:           g.Key,
                Entries:          g.Count(),
                TotalHits:        g.Sum(r => r.HitCount),
                TotalSavingsMs:   g.Sum(r => r.ActualWallTimeMs * (long)r.HitCount)))
            .OrderByDescending(b => b.TotalSavingsMs)
            .ToList();

        return new RenderSavingsSummary(
            TotalEntries:                       totalEntries,
            TotalHits:                          totalHits,
            EstimatedTotalSavingsMs:            totalSavingsMs,
            EstimatedTotalSavingsHumanReadable: RenderSavingsSummary.FormatHumanReadable(totalSavingsMs),
            TopReused:                          topReused,
            ByIntent:                           byIntent,
            ComputedAtUtc:                      nowUtc);
    }
}
