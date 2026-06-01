using System.Collections.Generic;
using System.Linq;
using System.Text;
using SharedLibrary.Narrative.Graph;
using SharedLibrary.Narrative.Memory;
using SharedLibrary.Narrative.Mutation;
using SharedLibrary.Narrative.State;

namespace SharedLibrary.Narrative.Vm;

/// <summary>
/// BNOS Commit 15 — soft validator that fires when a thread declared a
/// <c>memory.window</c> on its setup node but the window elapsed without a
/// matching <c>memory.payoff</c> tag downstream. Pure / deterministic.
/// </summary>
public sealed class DanglingForeshadowValidator : INarrativeValidator
{
    public string Label => ValidatorLabelMapper.LabelDanglingForeshadow;
    public bool   HardFail => false;

    public string? Inspect(NarrativeGraph graph, IReadOnlyList<NarrativeState> trajectory, NarrativeState latest)
    {
        var ledger = MemoryGraphAnalyzer.Derive(graph);
        if (ledger.Count == 0) return null;

        var now = latest.CurrentTimeSeconds;
        var dangling = ledger
            .Where(t => t.Status == MemoryThreadStatus.Open
                        && t.ExpectedPayoffWindowSeconds is int w
                        && now - t.SetupTimeSeconds > w)
            .ToList();
        if (dangling.Count == 0) return null;

        var sb = new StringBuilder();
        sb.Append("Dangling foreshadow at ").Append(now).Append("s: ");
        sb.Append(string.Join(", ", dangling.Select(t =>
            $"thread '{t.Name}' (setup={t.SetupNodeId}, window={t.ExpectedPayoffWindowSeconds}s) elapsed without payoff")));
        sb.Append('.');
        return sb.ToString();
    }
}
