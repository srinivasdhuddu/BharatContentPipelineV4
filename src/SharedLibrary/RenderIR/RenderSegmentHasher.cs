// VL.1 — Deterministic content-hash + segment-partition utilities for
// incremental render caching.  Pure functions, no I/O, no service coupling —
// lives in SharedLibrary so VideoLabService (VL.0) and CinematicRenderService
// share one definition of "what does this segment depend on".
//
// Hash determinism contract:
//   1. Same inputs in any order → same hash (sort by stable key before feed).
//   2. Floating-point time fields formatted with InvariantCulture + 3 dp.
//   3. SHA-256 hex (lowercase, 64 chars) — matches RenderInput.ContentHash format.
//   4. NO timestamps, NO Guids, NO machine-specific data folded in.
//
// Partition contract:
//   - Caller supplies non-overlapping [StartMs, StartMs+DurationMs) windows
//     in ascending StartMs order.  Returned segments mirror that order with
//     Index = position.
//   - A layer is included in a segment if its `startMs` ∈ [segStart, segEnd).
//     A track straddling a boundary belongs to the segment containing its start.
//   - Filters are bucketed the same way; audio graph is folded into every
//     segment's hash because audio is a global timeline (per spec §3.7 lanes
//     8/9/10) — any audio change dirties every video segment.

using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using SharedLibrary.Models.World;

namespace SharedLibrary.RenderIR;

public static class RenderSegmentHasher
{
    /// <summary>SHA-256 hex (lowercase, 64 chars) over the deterministic feed.</summary>
    public static string ComputeContentHash(
        IEnumerable<RenderInput> inputs,
        IEnumerable<RenderLayer> layers,
        IEnumerable<RenderFilter> filters,
        RenderAudioGraph? audio,
        RenderOutput output,
        double startMs,
        double durationMs)
    {
        var sb = new StringBuilder(1024);
        sb.Append("v1\n");

        // Window — formatted to fixed precision so jitter under 1ns doesn't dirty.
        sb.Append("win=").Append(F(startMs)).Append('|').Append(F(durationMs)).Append('\n');

        // Output — codec/dims/fps are part of the segment surface.
        sb.Append("out=")
          .Append(output.WidthPx).Append('x').Append(output.HeightPx).Append('@').Append(output.Fps)
          .Append(';').Append(output.Codec ?? "").Append(';').Append(output.Container ?? "")
          .Append('\n');

        // Inputs — dedup + sort by Id so order doesn't dirty.
        sb.Append("inputs=\n");
        foreach (var i in inputs.OrderBy(x => x.Id, StringComparer.Ordinal))
            sb.Append("  ").Append(i.Id).Append('|').Append(i.Kind).Append('|')
              .Append(i.ContentHash).Append('\n');

        // Layers — sort by Order so dedup-orderings produce identical hashes.
        sb.Append("layers=\n");
        foreach (var l in layers.OrderBy(x => x.Order))
        {
            sb.Append("  ").Append(l.Order).Append('|').Append(l.InputId).Append('|');
            foreach (var kvp in (l.Params ?? new Dictionary<string, string>())
                                .OrderBy(k => k.Key, StringComparer.Ordinal))
            {
                sb.Append(kvp.Key).Append('=').Append(kvp.Value ?? "").Append(';');
            }
            sb.Append('\n');
        }

        // Filters.
        sb.Append("filters=\n");
        foreach (var f in filters.OrderBy(x => x.Name, StringComparer.Ordinal))
        {
            sb.Append("  ").Append(f.Name).Append('|');
            foreach (var kvp in (f.Params ?? new Dictionary<string, string>())
                                .OrderBy(k => k.Key, StringComparer.Ordinal))
            {
                sb.Append(kvp.Key).Append('=').Append(kvp.Value ?? "").Append(';');
            }
            sb.Append('\n');
        }

        // Audio — folded in whole because it's a global timeline (any change
        // dirties every video segment under the current spec).
        sb.Append("audio=");
        if (audio is null)
        {
            sb.Append("null\n");
        }
        else
        {
            sb.Append("voice=").Append(string.Join(",",
                (audio.VoiceInputIds ?? Array.Empty<string>()).OrderBy(s => s, StringComparer.Ordinal))).Append('|');
            sb.Append("sfx=").Append(string.Join(",",
                (audio.SfxInputIds ?? Array.Empty<string>()).OrderBy(s => s, StringComparer.Ordinal))).Append('|');
            sb.Append("music=").Append(audio.MusicInputId ?? "").Append('\n');
        }

        var bytes = Encoding.UTF8.GetBytes(sb.ToString());
        var hash = SHA256.HashData(bytes);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    /// <summary>
    /// Partition a <see cref="SharedLibrary.Models.World.RenderIR"/> into segments.
    /// Caller supplies the scene-window list (non-overlapping, ascending StartMs).
    /// Returns N segments with Index = 0..N-1 and per-segment ContentHash.
    /// CachedMp4Path is always null at partition time — VideoLabService's
    /// <c>SegmentCache</c> populates it after lookup.
    /// </summary>
    public static IReadOnlyList<RenderSegment> Partition(
        SharedLibrary.Models.World.RenderIR ir,
        IReadOnlyList<(double StartMs, double DurationMs)> windows)
    {
        if (ir is null) throw new ArgumentNullException(nameof(ir));
        if (windows is null) throw new ArgumentNullException(nameof(windows));

        // Layers belong to the window containing their `startMs` param.
        // We index layers by their StartMs once for an O(N+M) bucketing.
        var layerStarts = ir.Layers
            .Select(l => (Layer: l, StartMs: TryParseDouble(l.Params, "startMs")))
            .ToArray();
        var filterStarts = ir.Filters
            .Select(f => (Filter: f, StartMs: TryParseDouble(f.Params, "startMs")))
            .ToArray();

        var segments = new List<RenderSegment>(windows.Count);
        for (int i = 0; i < windows.Count; i++)
        {
            var (winStart, winDur) = windows[i];
            var winEnd = winStart + winDur;

            var bucketLayers = layerStarts
                .Where(t => t.StartMs >= winStart && t.StartMs < winEnd)
                .OrderBy(t => t.Layer.Order)
                .Select(t => t.Layer)
                .ToList();

            var bucketFilters = filterStarts
                .Where(t => t.StartMs >= winStart && t.StartMs < winEnd)
                .OrderBy(t => t.Filter.Name, StringComparer.Ordinal)
                .Select(t => t.Filter)
                .ToList();

            // Inputs touched by this segment's layers — keeps the hash window-tight
            // so a layer change in segment 7 doesn't dirty segment 3.
            var bucketInputIds = bucketLayers.Select(l => l.InputId).ToHashSet(StringComparer.Ordinal);
            var bucketInputs = ir.Inputs.Where(x => bucketInputIds.Contains(x.Id)).ToList();

            var hash = ComputeContentHash(
                bucketInputs, bucketLayers, bucketFilters, ir.Audio, ir.Output,
                winStart, winDur);

            segments.Add(new RenderSegment(
                Index:         i,
                StartMs:       winStart,
                DurationMs:    winDur,
                ContentHash:   hash,
                CachedMp4Path: null,
                LayerOrders:   bucketLayers.Select(l => l.Order).ToArray()));
        }

        return segments;
    }

    private static string F(double v) => v.ToString("F3", CultureInfo.InvariantCulture);

    private static double TryParseDouble(IReadOnlyDictionary<string, string>? p, string key)
        => p is not null && p.TryGetValue(key, out var s) &&
           double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v)
            ? v : 0.0;
}
