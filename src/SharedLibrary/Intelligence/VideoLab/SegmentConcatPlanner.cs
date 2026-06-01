// VL.2.concat — Deterministic ffmpeg concat plan from a projected RenderIR.
//
// The last pure-projection step before shelling out to ffmpeg. Given a
// RenderIR with VL.1.bridge `Segments` populated and VL.2.resolve
// `CachedMp4Path` overlay applied, decide for each segment:
//   - COPY-MUX: ffmpeg `-c copy` from the cached MP4 (segment carries
//     a non-null CachedMp4Path).
//   - ENCODE:   render the IR slice to a temp MP4, then concat.
// Then emit a deterministic ffmpeg concat-demuxer text body — the literal
// bytes that go to disk and become ffmpeg's `-f concat -i ...` input.
//
// Why this is in SharedLibrary, not CinematicRenderService:
//   - The decision (copy vs encode) is policy, not I/O. Living here lets
//     IncrementalRenderer batch jobs, preview tooling, the Angular UI's
//     "what will be re-rendered" panel, and the future CompositeIncremental-
//     Renderer all consume one canonical plan shape.
//   - Concat-list text format is ffmpeg's stable contract — emitting it
//     here means VideoLabService/CinematicRenderService just write bytes
//     and shell out, no string-templating in the executor.
//
// Invariants locked by tests (SegmentConcatPlanTests):
//   1. Plan order = ir.Segments order (caller already chose this when
//      partitioning; concat must NOT re-sort).
//   2. Each segment maps to exactly one ConcatEntry — no drops, no dupes.
//   3. CachedMp4Path != null → kind=CopyMux, source=that path.
//      CachedMp4Path == null → kind=Encode, source=null (encoder fills).
//   4. Concat-list text uses the ffmpeg concat-demuxer grammar:
//        file '<path>'         (one per line, single-quoted; ' is escaped as '\'')
//        duration <seconds>    (durations in fractional seconds, F3 InvariantCulture)
//      and emits ONLY entries for already-resolved sources (CopyMux). Encode
//      entries are deferred — caller appends them after running the encoder.
//   5. Plan total duration = Σ segment.DurationMs (no rounding loss > 1 ms).
//   6. Empty IR or null Segments → empty plan, empty concat text, no throw.
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using SharedLibrary.Models.World;

namespace SharedLibrary.Intelligence.VideoLab;

public enum ConcatEntryKind
{
    /// <summary>Segment has a cached MP4 — concat via `-c copy` (copy-mux, fast).</summary>
    CopyMux = 1,
    /// <summary>Segment must be encoded from the IR slice (ffmpeg full encode).</summary>
    Encode = 2,
}

/// <summary>One row in a <see cref="SegmentConcatPlan"/>. Index matches the
/// segment's position in <c>RenderIR.Segments</c>.</summary>
public sealed record ConcatEntry(
    int Index,
    int SegmentIndex,                // mirrors RenderSegment.Index
    ConcatEntryKind Kind,
    string ContentHash,
    double StartMs,
    double DurationMs,
    /// <summary>Absolute path of the cached MP4 when Kind=CopyMux; null when Kind=Encode (encoder fills it post-render).</summary>
    string? Source);

/// <summary>The full concat plan: one entry per segment, in concat order.</summary>
public sealed record SegmentConcatPlan(
    IReadOnlyList<ConcatEntry> Entries,
    int CopyMuxCount,
    int EncodeCount,
    double TotalDurationMs);

public static class SegmentConcatPlanner
{
    /// <summary>
    /// Build a deterministic concat plan from a projected <see cref="RenderIR"/>.
    /// Caller is responsible for having populated <c>Segments</c> (via
    /// <see cref="IrSegmentSetProjection.ApplyTo"/>) and overlaid
    /// <c>CachedMp4Path</c> (via <see cref="IrSegmentSetProjection.WithCacheHits"/>
    /// or <see cref="IncrementalRenderPlanResolver.ToProjectedIrAsync"/>).
    /// </summary>
    public static SegmentConcatPlan Build(SharedLibrary.Models.World.RenderIR ir)
    {
        if (ir is null) throw new System.ArgumentNullException(nameof(ir));
        if (ir.Segments is null || ir.Segments.Count == 0)
            return new SegmentConcatPlan(System.Array.Empty<ConcatEntry>(), 0, 0, 0.0);

        var entries = new List<ConcatEntry>(ir.Segments.Count);
        int copyMux = 0, encode = 0;
        double total = 0;

        for (int i = 0; i < ir.Segments.Count; i++)
        {
            var s = ir.Segments[i];
            var kind = s.CachedMp4Path is null ? ConcatEntryKind.Encode : ConcatEntryKind.CopyMux;
            if (kind == ConcatEntryKind.CopyMux) copyMux++; else encode++;
            total += s.DurationMs;

            entries.Add(new ConcatEntry(
                Index:        i,
                SegmentIndex: s.Index,
                Kind:         kind,
                ContentHash:  s.ContentHash,
                StartMs:      s.StartMs,
                DurationMs:   s.DurationMs,
                Source:       s.CachedMp4Path));
        }

        return new SegmentConcatPlan(entries, copyMux, encode, total);
    }

    /// <summary>
    /// Render the <see cref="ConcatEntry"/> rows whose <see cref="ConcatEntry.Source"/>
    /// is already populated (CopyMux) into the ffmpeg concat-demuxer grammar.
    /// Encode entries are SKIPPED — caller is expected to render them first,
    /// then append their resulting paths via <see cref="AppendEncodedConcatLines"/>
    /// before passing the file to <c>ffmpeg -f concat -safe 0 -i &lt;file&gt;</c>.
    /// </summary>
    public static string EmitConcatListBody(SegmentConcatPlan plan)
    {
        if (plan is null) throw new System.ArgumentNullException(nameof(plan));
        var sb = new StringBuilder();
        foreach (var e in plan.Entries.Where(e => e.Kind == ConcatEntryKind.CopyMux && e.Source is not null))
            AppendConcatLine(sb, e.Source!, e.DurationMs);
        return sb.ToString();
    }

    /// <summary>Append concat lines for entries that were encoded post-plan.
    /// <paramref name="encodedPathBySegmentIndex"/> maps RenderSegment.Index → MP4 path.</summary>
    public static string AppendEncodedConcatLines(
        SegmentConcatPlan plan,
        IReadOnlyDictionary<int, string> encodedPathBySegmentIndex)
    {
        if (plan is null) throw new System.ArgumentNullException(nameof(plan));
        if (encodedPathBySegmentIndex is null) throw new System.ArgumentNullException(nameof(encodedPathBySegmentIndex));

        var sb = new StringBuilder();
        foreach (var e in plan.Entries)
        {
            string? path = e.Kind switch
            {
                ConcatEntryKind.CopyMux => e.Source,
                ConcatEntryKind.Encode  => encodedPathBySegmentIndex.TryGetValue(e.SegmentIndex, out var p) ? p : null,
                _ => null,
            };
            if (path is null) continue;     // missing encoded path — caller must surface this; we don't fabricate
            AppendConcatLine(sb, path, e.DurationMs);
        }
        return sb.ToString();
    }

    private static void AppendConcatLine(StringBuilder sb, string path, double durationMs)
    {
        // ffmpeg concat-demuxer grammar: single-quoted path, ' escaped as '\''
        // Duration in fractional seconds, InvariantCulture, F3 precision so
        // sub-millisecond jitter doesn't dirty re-emitted plans.
        sb.Append("file '").Append(path.Replace("'", "'\\''")).Append("'\n");
        sb.Append("duration ")
          .Append((durationMs / 1000.0).ToString("F3", CultureInfo.InvariantCulture))
          .Append('\n');
    }
}
