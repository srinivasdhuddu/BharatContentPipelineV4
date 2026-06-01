// VL.2 — Heuristic incremental renderer (cold-start; plan-only, no FFmpeg).
// Diffs old vs new IrSegmentSet and emits an IncrementalRenderPlan. The actual FFmpeg
// execution lands at the VideoLabService microservice batch (VL.x) behind this same
// interface — that batch will introduce CompositeIncrementalRenderer that takes the plan,
// runs FFmpeg only on DirtySegments, copy-muxes CachedSegments + UnchangedSegments, and
// concats per SceneConcatOrder. Cold-start is pure planner so the diff math is unit-testable.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using SharedLibrary.Contracts.VideoLab.V1;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed class HeuristicIncrementalRenderer : IIncrementalRenderer
{
    /// <summary>Per-segment render budget (ms). Sister of HeuristicEtaCalculator AI.3 averages.</summary>
    private const int AvgRenderMsPerSegment = 5_000;
    /// <summary>Cache lookup overhead per segment (ms). Negligible but non-zero.</summary>
    private const int CacheHitMsPerSegment = 200;
    /// <summary>Concat / copy-mux overhead per unchanged segment (ms).</summary>
    private const int CopyMuxMsPerSegment = 500;

    private readonly ISegmentCacheStore? _cache;

    /// <summary>Cache may be null in pure-plan tests; production wiring always passes a real store.</summary>
    public HeuristicIncrementalRenderer(ISegmentCacheStore? cache = null)
    {
        _cache = cache;
    }

    public async Task<IncrementalRenderPlan> PlanAsync(IrSegmentSet? oldSet, IrSegmentSet newSet, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(newSet);

        var dirty = new List<IrSegment>();
        var cached = new List<IrSegment>();
        var unchanged = new List<IrSegment>();

        // Build a hash-indexed lookup of the old segment set (if we have one).
        var oldByHash = oldSet?.Segments.ToDictionary(s => s.ContentHash, StringComparer.Ordinal)
                        ?? new Dictionary<string, IrSegment>(StringComparer.Ordinal);

        foreach (var seg in newSet.Segments.OrderBy(s => s.SceneNumber))
        {
            // Tier 1 — same hash present in the previous snapshot → unchanged, copy-mux from prior MP4.
            if (oldByHash.ContainsKey(seg.ContentHash))
            {
                unchanged.Add(seg);
                continue;
            }

            // Tier 2 — hash present in the global segment cache → copy-mux from cached file.
            if (_cache is not null)
            {
                var hit = await _cache.FindByHashAsync(seg.ContentHash, ct).ConfigureAwait(false);
                if (hit is not null)
                {
                    cached.Add(seg);
                    continue;
                }
            }

            // Tier 3 — must re-render.
            dirty.Add(seg);
        }

        var concatOrder = newSet.Segments.OrderBy(s => s.SceneNumber).Select(s => s.SceneNumber).ToArray();

        var estimatedMs =
            (dirty.Count * AvgRenderMsPerSegment) +
            (cached.Count * CacheHitMsPerSegment) +
            (unchanged.Count * CopyMuxMsPerSegment);

        return new IncrementalRenderPlan(
            JobId: newSet.JobId,
            OldSnapshotId: oldSet?.SnapshotId ?? Guid.Empty,
            NewSnapshotId: newSet.SnapshotId,
            DirtySegments: dirty,
            CachedSegments: cached,
            UnchangedSegments: unchanged,
            SceneConcatOrder: concatOrder,
            EstimatedWallTimeMs: estimatedMs,
            PlannedAtUtc: DateTime.UtcNow);
    }
}
