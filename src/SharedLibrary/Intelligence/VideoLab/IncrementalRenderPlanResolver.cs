   // VL.2.resolve — Cache-path resolution + projected-IR fusion for
// IncrementalRenderPlan. Closes the lossy hop in HeuristicIncrementalRenderer
// where cache hits are *flagged* but the resolved MP4 path is dropped on the
// floor, forcing every downstream consumer to re-query ISegmentCacheStore
// (wasted I/O + race against eviction).
//
// This file is pure projection — no new state, no new contracts. It composes:
//   1. ISegmentCacheStore.FindByHashAsync   (existing)
//   2. IrSegmentSetProjection.ApplyTo       (VL.1.bridge)
//   3. RenderIR.WithCacheHits               (VL.1.bridge)
// into one renderer-ready RenderIR carrying segments + cache hits in a single
// awaited call.
//
// Invariants locked by tests (IncrementalRenderPlanResolverTests):
//   1. ResolveCachedPathsAsync returns paths ONLY for plan.CachedSegments —
//      Dirty + Unchanged segments are never queried (they're not cache-tier).
//   2. If the cache evicts between Plan and Resolve (FindByHashAsync → null),
//      the segment is silently dropped from the resolution map. Caller
//      detecting a missing key knows to re-render that segment.
//   3. ToProjectedIrAsync output: Segments populated from set; CachedMp4Path
//      set ONLY on segments whose hash is in plan.CachedSegments AND still
//      present in the cache.
//   4. Resolution preserves byte-for-byte the ContentHash from plan.CachedSegments.
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using SharedLibrary.Contracts.VideoLab.V1;
using SharedLibrary.Models.World;

namespace SharedLibrary.Intelligence.VideoLab;

public static class IncrementalRenderPlanResolver
{
    /// <summary>
    /// Re-query the cache for every <see cref="IncrementalRenderPlan.CachedSegments"/>
    /// entry and return a hash→<c>CachedMp4Path</c> map. Eviction races (cache
    /// returned a hit during Plan but no longer holds it) are silently dropped
    /// — caller detects via missing key and falls back to re-render.
    /// </summary>
    public static async Task<IReadOnlyDictionary<string, string>> ResolveCachedPathsAsync(
        this IncrementalRenderPlan plan,
        ISegmentCacheStore cache,
        CancellationToken ct = default)
    {
        if (plan  is null) throw new System.ArgumentNullException(nameof(plan));
        if (cache is null) throw new System.ArgumentNullException(nameof(cache));

        var map = new Dictionary<string, string>(plan.CachedSegments.Count, System.StringComparer.Ordinal);
        foreach (var seg in plan.CachedSegments)
        {
            // Defensive: a buggy renderer could have flagged the same hash twice.
            if (map.ContainsKey(seg.ContentHash)) continue;

            var hit = await cache.FindByHashAsync(seg.ContentHash, ct).ConfigureAwait(false);
            if (hit is null) continue;            // race: cache evicted between Plan and Resolve

            map[seg.ContentHash] = hit.CachedMp4Path;
        }
        return map;
    }

    /// <summary>
    /// One-shot fusion: project the segment set onto the IR, then overlay
    /// cache hits resolved from the supplied <see cref="ISegmentCacheStore"/>.
    /// Returns a renderer-ready <see cref="RenderIR"/> whose
    /// <c>Segments</c> field is populated and whose <c>CachedMp4Path</c> is set
    /// on every segment that the plan flagged as cache-tier AND that is still
    /// in the cache at resolve time.
    /// </summary>
    public static async Task<SharedLibrary.Models.World.RenderIR> ToProjectedIrAsync(
        this IncrementalRenderPlan plan,
        SharedLibrary.Models.World.RenderIR ir,
        IrSegmentSet set,
        ISegmentCacheStore cache,
        CancellationToken ct = default)
    {
        if (plan  is null) throw new System.ArgumentNullException(nameof(plan));
        if (ir    is null) throw new System.ArgumentNullException(nameof(ir));
        if (set   is null) throw new System.ArgumentNullException(nameof(set));
        if (cache is null) throw new System.ArgumentNullException(nameof(cache));

        var hits = await plan.ResolveCachedPathsAsync(cache, ct).ConfigureAwait(false);
        return set.ApplyTo(ir).WithCacheHits(hits);
    }
}
