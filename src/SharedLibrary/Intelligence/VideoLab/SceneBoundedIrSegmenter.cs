// VL.1 — Scene-bounded IR segmenter.
// Walks the master timeline, splits the RenderIR into per-scene segments. A layer/filter
// belongs to a segment if its [startMs, startMs+durMs) interval overlaps the scene window.
// Audio assets (voice/sfx/music) are global to the IR — they don't restrict segmentation,
// but they DO contribute to every segment's hash via the global suffix in Sha256SegmentHasher.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using SharedLibrary.Contracts.VideoLab.V1;
using RenderIRDoc = SharedLibrary.Models.World.RenderIR;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed class SceneBoundedIrSegmenter : IIrSegmenter
{
    private readonly ISegmentHasher _hasher;

    public SceneBoundedIrSegmenter(ISegmentHasher hasher) => _hasher = hasher;

    public IrSegmentSet Segment(Guid jobId, Guid snapshotId, RenderIRDoc ir, IReadOnlyList<SceneBoundary> sceneBoundaries)
    {
        ArgumentNullException.ThrowIfNull(ir);
        ArgumentNullException.ThrowIfNull(sceneBoundaries);

        var ordered = sceneBoundaries.OrderBy(b => b.SceneNumber).ToList();
        var segments = new List<IrSegment>(ordered.Count);

        foreach (var bound in ordered)
        {
            // Layers contributing to this scene window.
            var layerOrders = new List<int>();
            var inputIdSet = new HashSet<string>(StringComparer.Ordinal);
            foreach (var layer in ir.Layers)
            {
                if (!TryGetWindow(layer.Params, out var startMs, out var durMs)) continue;
                if (Overlaps(startMs, startMs + durMs, bound.InTimeMs, bound.OutTimeMs))
                {
                    layerOrders.Add(layer.Order);
                    inputIdSet.Add(layer.InputId);
                }
            }

            // Filters contributing to this scene window (Fx + camera).
            var filterNames = new List<string>();
            foreach (var filter in ir.Filters)
            {
                if (filter.Name.StartsWith("camera", StringComparison.Ordinal))
                {
                    // Camera filter is global per IR; include it on every segment so a camera
                    // change invalidates every segment (correct — camera affects every frame).
                    filterNames.Add(filter.Name);
                    continue;
                }
                if (!TryGetWindow(filter.Params, out var startMs, out var durMs)) continue;
                if (Overlaps(startMs, startMs + durMs, bound.InTimeMs, bound.OutTimeMs))
                    filterNames.Add(filter.Name);
            }

            var hash = _hasher.Hash(ir, inputIdSet.ToArray(), layerOrders, filterNames);

            segments.Add(new IrSegment(
                SceneNumber: bound.SceneNumber,
                InTimeMs: bound.InTimeMs,
                OutTimeMs: bound.OutTimeMs,
                ContentHash: hash,
                InputIds: inputIdSet.OrderBy(x => x, StringComparer.Ordinal).ToArray(),
                LayerOrders: layerOrders.OrderBy(x => x).ToArray(),
                FilterNames: filterNames.OrderBy(x => x, StringComparer.Ordinal).ToArray()));
        }

        var totalMs = segments.Count == 0 ? 0 : segments.Max(s => s.OutTimeMs);
        return new IrSegmentSet(jobId, snapshotId, ir.Version, totalMs, segments, DateTime.UtcNow);
    }

    private static bool TryGetWindow(IReadOnlyDictionary<string, string> p, out int startMs, out int durMs)
    {
        startMs = 0; durMs = 0;
        if (!p.TryGetValue("startMs", out var s) || !p.TryGetValue("durMs", out var d)) return false;
        if (!int.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var sStart)) return false;
        if (!int.TryParse(d, NumberStyles.Float, CultureInfo.InvariantCulture, out var sDur)) return false;
        startMs = sStart; durMs = sDur;
        return true;
    }

    private static bool Overlaps(int a0, int a1, int b0, int b1) => a0 < b1 && b0 < a1;
}
