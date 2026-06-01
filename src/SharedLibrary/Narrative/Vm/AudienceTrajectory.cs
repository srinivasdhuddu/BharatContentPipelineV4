using System.Collections.Generic;
using SharedLibrary.Narrative.Audience;
using SharedLibrary.Narrative.Graph;
using SharedLibrary.Narrative.State;

namespace SharedLibrary.Narrative.Vm;

/// <summary>
/// BNOS Commit 14 — pure helper that replays a VM trajectory through an
/// <see cref="IAudienceSimulator"/> to produce the parallel audience-state
/// trajectory. Reused by both audience validators and (Phase I §H-4) the
/// audience-trace collector that POSTs traces to IntelligenceService.
/// </summary>
public static class AudienceTrajectory
{
    /// <summary>
    /// Returns the audience state at every step of <paramref name="trajectory"/>,
    /// starting from <see cref="AudienceState.Initial"/>. One entry per VM step.
    /// </summary>
    public static IReadOnlyList<AudienceState> Replay(
        IAudienceSimulator sim,
        NarrativeGraph graph,
        IReadOnlyList<NarrativeState> trajectory)
    {
        var states = new List<AudienceState>(trajectory.Count);
        var prev = AudienceState.Initial;
        foreach (var step in trajectory)
        {
            var stepResult = prev;
            foreach (var nodeId in step.ActiveNodeIds)
            {
                if (!graph.NodeById.TryGetValue(nodeId, out var node)) continue;
                stepResult = sim.Step(stepResult, node);
            }
            states.Add(stepResult);
            prev = stepResult;
        }
        return states;
    }
}
