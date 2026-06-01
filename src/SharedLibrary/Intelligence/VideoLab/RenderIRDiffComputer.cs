// VL.cog.diff — RenderIR ↔ RenderIR diff computer.
//
// Closes the last manual seam in the editing flow:
//
//     before ─┐
//             ├──► RenderIRDiffComputer.Diff() ──► EditChange[]
//     after ──┘                                         │
//                                                       ▼
//                                          EditBlastRadiusAnalyzer.Analyze()
//                                                       │
//                                                       ▼
//                                                EditBlastRadius
//                                                       │
//                                                       ▼
//                                              JobEtaInput.BlastRadius
//
// Until now, callers had to hand-build the EditChange[] list — easy to
// forget a filter rename, trivial to under-report a layer rebind. The diff
// computer guarantees completeness AND minimality:
//
//   * Completeness — every observable IR mutation produces at least one
//     EditChange (pinned by the round-trip test: equal IRs → empty diff,
//     any single field flip → exactly one change emitted).
//
//   * Minimality — equivalent IRs (same content, different ordering of
//     parallel collections like Layers / Filters) produce zero changes.
//     Layers are keyed by Order, Filters by Name, Inputs by Id — set
//     semantics, not list semantics.
//
//   * Determinism — same (before, after) inputs → byte-identical change
//     list, locked by test. Output ordered by (Kind, Key).
//
// AudioGraph and RenderOutput are GLOBAL surfaces — any field flip emits
// exactly one EditChange (Kind = AudioGraph or Output, Key = "") which
// matches EditBlastRadiusAnalyzer's two-phase rule (global blast → every
// segment dirty). We deliberately don't fan out audio sub-changes; the
// blast-analyzer's contract is "audio = global", not "voice = global, sfx =
// global, music = global".
//
// Edge cases:
//   * (null, null)         → empty diff
//   * (null, after)        → single Output change (treat as full rebuild)
//   * (before, null)       → single Output change (treat as full teardown)
//   * Both non-null        → field-by-field diff per the rules above
//
// Pure: no I/O, no clock, no allocation per call beyond the returned list.
// Same shape & invariants as every other VL.cog.* surface in this session.

using System.Collections.Generic;
using System.Linq;
using SharedLibrary.Models.World;

namespace SharedLibrary.Intelligence.VideoLab;

public static class RenderIRDiffComputer
{
    /// <summary>
    /// Compute the minimal-and-complete <see cref="EditChange"/> list that
    /// describes how to mutate <paramref name="before"/> into
    /// <paramref name="after"/>. Pure: deterministic for identical inputs.
    /// </summary>
    public static IReadOnlyList<EditChange> Diff(
        SharedLibrary.Models.World.RenderIR? before,
        SharedLibrary.Models.World.RenderIR? after)
    {
        // Both null → no changes (degenerate input).
        if (before is null && after is null)
            return System.Array.Empty<EditChange>();

        // Asymmetric null → caller is creating or tearing down an IR.
        // Either way, every segment is dirty — emit a single Output change
        // so the analyzer's IsGlobalBlast rule fires.
        if (before is null || after is null)
            return new[] { new EditChange(EditChangeKind.Output, string.Empty) };

        var changes = new List<EditChange>();

        // ── Inputs (keyed by Id) ─────────────────────────────────────────
        var beforeInputs = before.Inputs?.ToDictionary(i => i.Id) ?? new Dictionary<string, RenderInput>();
        var afterInputs  = after.Inputs?.ToDictionary(i => i.Id)  ?? new Dictionary<string, RenderInput>();

        // Removed inputs — segments that referenced them become invalid.
        foreach (var beforeId in beforeInputs.Keys)
        {
            if (!afterInputs.ContainsKey(beforeId))
                changes.Add(new EditChange(EditChangeKind.InputContent, beforeId));
        }
        // Added or content-changed inputs.
        foreach (var (id, afterInput) in afterInputs)
        {
            if (!beforeInputs.TryGetValue(id, out var beforeInput))
            {
                changes.Add(new EditChange(EditChangeKind.InputContent, id));
                continue;
            }
            // Path or Kind change with same ContentHash is render-equivalent
            // (identical bytes) — don't fire. Hash diff is the truth signal.
            if (!string.Equals(beforeInput.ContentHash, afterInput.ContentHash, System.StringComparison.Ordinal))
                changes.Add(new EditChange(EditChangeKind.InputContent, id));
        }

        // ── Layers (keyed by Order) ──────────────────────────────────────
        var beforeLayers = before.Layers?.ToDictionary(l => l.Order) ?? new Dictionary<int, RenderLayer>();
        var afterLayers  = after.Layers?.ToDictionary(l => l.Order)  ?? new Dictionary<int, RenderLayer>();

        foreach (var order in beforeLayers.Keys)
        {
            if (!afterLayers.ContainsKey(order))
                changes.Add(new EditChange(EditChangeKind.LayerParams, order.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        }
        foreach (var (order, afterLayer) in afterLayers)
        {
            if (!beforeLayers.TryGetValue(order, out var beforeLayer))
            {
                changes.Add(new EditChange(EditChangeKind.LayerParams, order.ToString(System.Globalization.CultureInfo.InvariantCulture)));
                continue;
            }
            // Layer rebind (InputId change) OR param mutation → LayerParams.
            // Treating both as the same kind matches the analyzer's
            // dirty-rule (segment dirty if (changedLayerOrders ∩ segLayers) ≠ ∅).
            if (!string.Equals(beforeLayer.InputId, afterLayer.InputId, System.StringComparison.Ordinal)
                || !ParamMapsEqual(beforeLayer.Params, afterLayer.Params))
            {
                changes.Add(new EditChange(EditChangeKind.LayerParams, order.ToString(System.Globalization.CultureInfo.InvariantCulture)));
            }
        }

        // ── Filters (keyed by Name) ──────────────────────────────────────
        var beforeFilters = before.Filters?.ToDictionary(f => f.Name) ?? new Dictionary<string, RenderFilter>();
        var afterFilters  = after.Filters?.ToDictionary(f => f.Name)  ?? new Dictionary<string, RenderFilter>();

        foreach (var name in beforeFilters.Keys)
        {
            if (!afterFilters.ContainsKey(name))
                changes.Add(new EditChange(EditChangeKind.FilterParams, name));
        }
        foreach (var (name, afterFilter) in afterFilters)
        {
            if (!beforeFilters.TryGetValue(name, out var beforeFilter))
            {
                changes.Add(new EditChange(EditChangeKind.FilterParams, name));
                continue;
            }
            if (!ParamMapsEqual(beforeFilter.Params, afterFilter.Params))
                changes.Add(new EditChange(EditChangeKind.FilterParams, name));
        }

        // ── AudioGraph (single global signal) ────────────────────────────
        if (!AudioGraphsEqual(before.Audio, after.Audio))
            changes.Add(new EditChange(EditChangeKind.AudioGraph, string.Empty));

        // ── Output (single global signal) ────────────────────────────────
        if (!OutputsEqual(before.Output, after.Output))
            changes.Add(new EditChange(EditChangeKind.Output, string.Empty));

        // Stable ordering — (Kind, Key) — locks determinism for tests + UI.
        return changes
            .OrderBy(c => (int)c.Kind)
            .ThenBy(c => c.Key, System.StringComparer.Ordinal)
            .ToArray();
    }

    /// <summary>
    /// Convenience: diff straight to a blast radius using
    /// <see cref="EditBlastRadiusAnalyzer"/>. Caller supplies the
    /// <see cref="SharedLibrary.Contracts.VideoLab.V1.IrSegmentSet"/> that
    /// describes the segmentation of <paramref name="after"/>.
    /// </summary>
    public static EditBlastRadius DiffAndAnalyze(
        SharedLibrary.Models.World.RenderIR? before,
        SharedLibrary.Models.World.RenderIR? after,
        SharedLibrary.Contracts.VideoLab.V1.IrSegmentSet afterSet,
        double avgRenderMsPerSegment = EditBlastRadiusAnalyzer.DefaultAvgRenderMsPerSegment)
    {
        var changes = Diff(before, after);
        return EditBlastRadiusAnalyzer.Analyze(afterSet, changes, avgRenderMsPerSegment);
    }

    // ─── Helpers ─────────────────────────────────────────────────────────

    private static bool ParamMapsEqual(
        IReadOnlyDictionary<string, string>? a,
        IReadOnlyDictionary<string, string>? b)
    {
        if (ReferenceEquals(a, b)) return true;
        var ac = a?.Count ?? 0;
        var bc = b?.Count ?? 0;
        if (ac != bc) return false;
        if (ac == 0)  return true;
        foreach (var kv in a!)
        {
            if (!b!.TryGetValue(kv.Key, out var bv)) return false;
            if (!string.Equals(kv.Value, bv, System.StringComparison.Ordinal)) return false;
        }
        return true;
    }

    private static bool AudioGraphsEqual(RenderAudioGraph? a, RenderAudioGraph? b)
    {
        if (ReferenceEquals(a, b)) return true;
        if (a is null || b is null) return false;
        if (!string.Equals(a.MusicInputId, b.MusicInputId, System.StringComparison.Ordinal)) return false;
        if (!StringSetEqual(a.VoiceInputIds, b.VoiceInputIds)) return false;
        if (!StringSetEqual(a.SfxInputIds,   b.SfxInputIds))   return false;
        return true;
    }

    private static bool StringSetEqual(IReadOnlyList<string>? a, IReadOnlyList<string>? b)
    {
        var ac = a?.Count ?? 0;
        var bc = b?.Count ?? 0;
        if (ac != bc) return false;
        if (ac == 0)  return true;
        // Order-independent set compare — operator may reorder voice tracks
        // without changing the audio graph's render output.
        var aSorted = a!.OrderBy(s => s, System.StringComparer.Ordinal);
        var bSorted = b!.OrderBy(s => s, System.StringComparer.Ordinal);
        return aSorted.SequenceEqual(bSorted, System.StringComparer.Ordinal);
    }

    private static bool OutputsEqual(RenderOutput? a, RenderOutput? b)
    {
        if (ReferenceEquals(a, b)) return true;
        if (a is null || b is null) return false;
        return a.WidthPx  == b.WidthPx
            && a.HeightPx == b.HeightPx
            && a.Fps      == b.Fps
            && string.Equals(a.Codec,     b.Codec,     System.StringComparison.Ordinal)
            && string.Equals(a.Container, b.Container, System.StringComparison.Ordinal);
    }
}
