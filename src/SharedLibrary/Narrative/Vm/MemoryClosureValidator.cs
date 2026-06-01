using System.Collections.Generic;
using System.Linq;
using System.Text;
using SharedLibrary.Narrative.Graph;
using SharedLibrary.Narrative.Memory;
using SharedLibrary.Narrative.Mutation;
using SharedLibrary.Narrative.State;

namespace SharedLibrary.Narrative.Vm;

/// <summary>
/// BNOS Commit 15 — soft validator that closes critic-response gap G3 by
/// surfacing open <see cref="MemoryThread"/> instances at end-of-graph.
///
/// <para>
/// Pairs with <see cref="DanglingForeshadowValidator"/> (mid-graph window
/// elapsed) and the <c>InjectPayoffNodeMutator</c>. Pure / deterministic /
/// no IO (§I-2). Soft-fail.
/// </para>
/// </summary>
public sealed class MemoryClosureValidator : INarrativeValidator
{
    public string Label => ValidatorLabelMapper.LabelUnresolvedThread;
    public bool   HardFail => false;

    public string? Inspect(NarrativeGraph graph, IReadOnlyList<NarrativeState> trajectory, NarrativeState latest)
    {
        var totalDuration = graph.Nodes.Sum(n => n.DurationSeconds);
        if (latest.CurrentTimeSeconds < totalDuration) return null;

        var ledger = MemoryGraphAnalyzer.Derive(graph);
        var unresolved = ledger.Where(t => t.Status == MemoryThreadStatus.Open).ToList();
        if (unresolved.Count == 0) return null;

        var sb = new StringBuilder();
        sb.Append("Unresolved threads at end-of-graph (").Append(latest.CurrentTimeSeconds).Append("s): ");
        sb.Append(string.Join(", ", unresolved.Select(t => $"'{t.Name}' (setup={t.SetupNodeId})")));
        sb.Append('.');
        return sb.ToString();
    }
}
