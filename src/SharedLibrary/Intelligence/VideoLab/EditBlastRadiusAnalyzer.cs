// VL.cog.blast — Edit blast-radius analyzer (predictive cognitive surface).
//
// Existing chain (VL.1 → VL.1.bridge → VL.2.resolve → VL.2.concat) is
// REACTIVE: hashes are recomputed AFTER the operator saves and the dirty set
// emerges as a side-effect. This analyzer is PREDICTIVE: given a list of
// proposed EditChange mutations the operator hasn't committed yet, compute
// the exact dirty-segment set + estimated extra render time + first/last
// affected timeline position. Drives the timeline editor's "what will this
// edit cost?" inline preview before the Save button is clicked.
//
// Why this is in SharedLibrary, not VideoLabService or the Angular UI:
//   - Orchestrator's auto-save throttler can use it to skip re-render when
//     blast radius is zero.
//   - CompositeIncrementalRenderer can use it to short-circuit Plan when the
//     mutation is a known no-op (e.g. operator toggled a filter off then on).
//   - The Director Agent (TimelineService) can use it to weight suggestions
//     by their blast radius — prefer "low-cost" edits when scoring a fix.
//
// Design:
//   - Operates on IrSegmentSet (canonical V1 contract that carries InputIds,
//     LayerOrders, FilterNames per segment), NOT RenderIR (which doesn't
//     store the per-segment filter names yet).
//   - Pure: no I/O, no hash recomputation, no side effects.
//   - Determinism: same set + same changes → byte-identical result.
//   - Two-phase dirty rule:
//       1. If any change is AudioGraph or Output → IsGlobalBlast=true, every
//          segment dirty (these are global per spec §3.7 — see also the
//          audio-folding contract locked in RenderSegmentHasher).
//       2. Otherwise per-segment dirty iff:
//            (changedInputIds  ∩ segment.InputIds)   ≠ ∅, OR
//            (changedLayerOrders ∩ segment.LayerOrders) ≠ ∅, OR
//            (changedFilterNames ∩ segment.FilterNames) ≠ ∅
//   - Cost model matches HeuristicIncrementalRenderer's 5_000ms per dirty
//     segment, so the predicted cost equals the eventual planned cost when
//     the operator does commit.
using System.Collections.Generic;
using System.Linq;
using SharedLibrary.Contracts.VideoLab.V1;

namespace SharedLibrary.Intelligence.VideoLab;

/// <summary>The kinds of mutations the operator can stage against a RenderIR.</summary>
public enum EditChangeKind
{
    /// <summary>An input asset's ContentHash changed (re-rendered image, swapped voice take, …). Key = InputId.</summary>
    InputContent = 1,
    /// <summary>A layer's params changed (startMs, easing, parallax, …). Key = layer Order as string.</summary>
    LayerParams = 2,
    /// <summary>A filter's params changed (intensity, color grade, …). Key = Filter.Name.</summary>
    FilterParams = 3,
    /// <summary>The audio graph (voice/sfx/music) was mutated. Key = "" (always global). Dirties every segment.</summary>
    AudioGraph = 4,
    /// <summary>Output codec/dims/fps changed. Key = "" (always global). Dirties every segment.</summary>
    Output = 5,
}

/// <summary>One proposed mutation. <see cref="Key"/> meaning depends on <see cref="Kind"/>.</summary>
public sealed record EditChange(EditChangeKind Kind, string Key);

/// <summary>The predicted impact of applying a list of <see cref="EditChange"/> to an <see cref="IrSegmentSet"/>.</summary>
public sealed record EditBlastRadius(
    int DirtySegmentCount,
    int TotalSegmentCount,
    /// <summary>Indices into <c>set.Segments</c> (NOT SceneNumbers — Segments order is contiguous).</summary>
    IReadOnlyList<int> DirtySegmentIndices,
    /// <summary>SceneNumbers of dirty segments — convenient for operator UI labelling.</summary>
    IReadOnlyList<int> DirtySceneNumbers,
    IReadOnlyList<EditChange> AppliedChanges,
    /// <summary>Predicted incremental render time (matches HeuristicIncrementalRenderer's per-segment budget).</summary>
    double EstimatedExtraRenderMs,
    /// <summary>Earliest InTimeMs across dirty segments. Defaults to 0 when no dirty.</summary>
    int FirstDirtyStartMs,
    /// <summary>Latest OutTimeMs across dirty segments. Defaults to 0 when no dirty.</summary>
    int LastDirtyEndMs,
    /// <summary>True if any change is AudioGraph or Output (every segment dirty regardless of refs).</summary>
    bool IsGlobalBlast)
{
    /// <summary>Convenience: 0..1 ratio for UI progress bars / colour grading.</summary>
    public double DirtyFraction => TotalSegmentCount == 0
        ? 0.0
        : (double)DirtySegmentCount / TotalSegmentCount;

    /// <summary>True when no segment would dirty — operator save can short-circuit.</summary>
    public bool IsNoOp => DirtySegmentCount == 0;
}

public static class EditBlastRadiusAnalyzer
{
    /// <summary>HeuristicIncrementalRenderer.AvgRenderMsPerSegment mirror — keep in sync.</summary>
    public const double DefaultAvgRenderMsPerSegment = 5_000;

    public static EditBlastRadius Analyze(
        IrSegmentSet set,
        IReadOnlyList<EditChange> changes,
        double avgRenderMsPerSegment = DefaultAvgRenderMsPerSegment)
    {
        if (set     is null) throw new System.ArgumentNullException(nameof(set));
        if (changes is null) throw new System.ArgumentNullException(nameof(changes));

        if (set.Segments.Count == 0)
        {
            return new EditBlastRadius(
                DirtySegmentCount:       0,
                TotalSegmentCount:       0,
                DirtySegmentIndices:     System.Array.Empty<int>(),
                DirtySceneNumbers:       System.Array.Empty<int>(),
                AppliedChanges:          changes.ToArray(),
                EstimatedExtraRenderMs:  0,
                FirstDirtyStartMs:       0,
                LastDirtyEndMs:          0,
                IsGlobalBlast:           false);
        }

        // Phase 1 — global blast detection.
        var isGlobal = changes.Any(c => c.Kind == EditChangeKind.AudioGraph
                                     || c.Kind == EditChangeKind.Output);

        var changedInputIds   = changes.Where(c => c.Kind == EditChangeKind.InputContent)
                                       .Select(c => c.Key)
                                       .ToHashSet(System.StringComparer.Ordinal);
        var changedLayerOrders = new HashSet<int>(changes
                                       .Where(c => c.Kind == EditChangeKind.LayerParams)
                                       .Select(c => int.TryParse(c.Key, out var o) ? o : -1)
                                       .Where(o => o >= 0));
        var changedFilterNames = changes.Where(c => c.Kind == EditChangeKind.FilterParams)
                                       .Select(c => c.Key)
                                       .ToHashSet(System.StringComparer.Ordinal);

        // Phase 2 — per-segment dirty decision.
        var dirtyIdx = new List<int>(set.Segments.Count);
        var dirtyScn = new List<int>(set.Segments.Count);
        int firstStart = int.MaxValue;
        int lastEnd    = int.MinValue;

        for (int i = 0; i < set.Segments.Count; i++)
        {
            var seg = set.Segments[i];
            bool dirty = isGlobal
                || seg.InputIds.Any(id => changedInputIds.Contains(id))
                || seg.LayerOrders.Any(o => changedLayerOrders.Contains(o))
                || seg.FilterNames.Any(n => changedFilterNames.Contains(n));

            if (!dirty) continue;

            dirtyIdx.Add(i);
            dirtyScn.Add(seg.SceneNumber);
            if (seg.InTimeMs  < firstStart) firstStart = seg.InTimeMs;
            if (seg.OutTimeMs > lastEnd)    lastEnd    = seg.OutTimeMs;
        }

        if (dirtyIdx.Count == 0) { firstStart = 0; lastEnd = 0; }

        return new EditBlastRadius(
            DirtySegmentCount:       dirtyIdx.Count,
            TotalSegmentCount:       set.Segments.Count,
            DirtySegmentIndices:     dirtyIdx,
            DirtySceneNumbers:       dirtyScn,
            AppliedChanges:          changes.ToArray(),
            EstimatedExtraRenderMs:  dirtyIdx.Count * avgRenderMsPerSegment,
            FirstDirtyStartMs:       firstStart,
            LastDirtyEndMs:          lastEnd,
            IsGlobalBlast:           isGlobal);
    }
}
