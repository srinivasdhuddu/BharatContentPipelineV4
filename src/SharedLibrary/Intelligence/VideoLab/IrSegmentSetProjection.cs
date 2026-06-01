// VL.1.bridge — Projection from the canonical IrSegmentSet (V1 contract) onto
// the schema-level RenderIR.Segments field added in VL.1.
//
// Why this exists:
//   - SceneBoundedIrSegmenter produces an IrSegmentSet (segments + jobId +
//     snapshotId + timestamps) — that's the right shape for the cache + snapshot
//     stores, but it lives *outside* the RenderIR.
//   - VL.1 added an optional RenderIR.Segments field so any downstream IR
//     consumer (CinematicRenderService, IncrementalRenderer, preview tooling)
//     can read segments without also having to know about IrSegmentSet.
//   - This file is the ONE canonical projection between the two shapes. Pure
//     function, no I/O, deterministic.
//
// Invariants locked here (tests live in VideoLab projection lint):
//   1. Segment count + order is preserved (input order = output order).
//   2. Per-segment ContentHash is preserved byte-for-byte (no re-hashing,
//      no normalization) — the canonical hasher's output is the contract.
//   3. RenderSegment.LayerOrders is the same list as IrSegment.LayerOrders.
//   4. RenderSegment.Index = position in the IrSegmentSet (0-based), NOT
//      the SceneNumber — Index is contiguous, SceneNumber may not be.
//   5. RenderSegment.CachedMp4Path is always null at projection time. It's
//      populated later by SegmentCache lookup, never by the projection.
//   6. Projection is idempotent: ApplyTo(ApplyTo(ir)) == ApplyTo(ir).
using System.Collections.Generic;
using System.Linq;
using SharedLibrary.Contracts.VideoLab.V1;
using SharedLibrary.Models.World;
// NOTE: do not `using SharedLibrary.RenderIR` here — that namespace folder
// shadows the `RenderIR` record type. We reference the type fully-qualified
// via `SharedLibrary.Models.World.RenderIR` below.

namespace SharedLibrary.Intelligence.VideoLab;

public static class IrSegmentSetProjection
{
    /// <summary>
    /// Project the canonical <see cref="IrSegmentSet"/> onto a copy of the
    /// supplied <see cref="RenderIR"/> by populating its <c>Segments</c>
    /// field. The original IR is not mutated (records are immutable);
    /// callers receive a new <see cref="RenderIR"/> with everything else
    /// preserved.
    /// </summary>
    public static SharedLibrary.Models.World.RenderIR ApplyTo(this IrSegmentSet set, SharedLibrary.Models.World.RenderIR ir)
    {
        if (set is null) throw new System.ArgumentNullException(nameof(set));
        if (ir  is null) throw new System.ArgumentNullException(nameof(ir));

        var segments = new List<RenderSegment>(set.Segments.Count);
        for (int i = 0; i < set.Segments.Count; i++)
        {
            var s = set.Segments[i];
            segments.Add(new RenderSegment(
                Index:         i,
                StartMs:       s.InTimeMs,
                DurationMs:    s.DurationMs,
                ContentHash:   s.ContentHash,   // byte-for-byte from canonical hasher
                CachedMp4Path: null,            // populated later by SegmentCache
                LayerOrders:   s.LayerOrders));
        }

        return ir with { Segments = segments };
    }

    /// <summary>
    /// Resolve the cache hits for an already-projected IR by overlaying
    /// <c>CachedMp4Path</c> on every segment whose <c>ContentHash</c> appears
    /// in the supplied lookup. Pure projection — does not perform I/O,
    /// callers fetch the lookup from <see cref="ISegmentCacheStore"/>.
    /// Segments whose hash is not in the lookup keep <c>CachedMp4Path = null</c>.
    /// </summary>
    public static SharedLibrary.Models.World.RenderIR WithCacheHits(this SharedLibrary.Models.World.RenderIR ir, IReadOnlyDictionary<string, string> hashToMp4Path)
    {
        if (ir is null) throw new System.ArgumentNullException(nameof(ir));
        if (hashToMp4Path is null) throw new System.ArgumentNullException(nameof(hashToMp4Path));
        if (ir.Segments is null || ir.Segments.Count == 0) return ir;

        var updated = ir.Segments
            .Select(s => hashToMp4Path.TryGetValue(s.ContentHash, out var path)
                ? s with { CachedMp4Path = path }
                : s)
            .ToList();

        return ir with { Segments = updated };
    }
}
