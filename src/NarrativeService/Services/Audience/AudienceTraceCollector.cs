using System;
using System.Collections.Generic;
using SharedLibrary.Narrative.Audience;
using SharedLibrary.Narrative.Graph;
using SharedLibrary.Narrative.State;
using SharedLibrary.Narrative.Vm;

namespace NarrativeService.Services.Audience;

/// <summary>
/// BNOS Phase I §H-4 — pure helper that turns a (graph + VM trajectory)
/// pair into a list of <see cref="AudienceTraceItem"/> rows ready for
/// <see cref="IAudienceTraceWriter.AppendBatchAsync"/>.
///
/// <para>
/// Uses <see cref="AudienceTrajectory.Replay"/> to produce one audience
/// snapshot per VM step, then projects each snapshot to a wire-shape
/// item indexed by step.
/// </para>
/// <para>
/// Pure / deterministic. No clock, no random, no IO. The simulator's
/// <see cref="IAudienceSimulator.Name"/> is captured per row so
/// downstream analytics can group traces by the producing model
/// (today: <c>"deterministic-audience-v1"</c>).
/// </para>
/// </summary>
public static class AudienceTraceCollector
{
    /// <summary>
    /// Collects audience traces for a completed VM run.
    /// Returns an empty list when the trajectory is empty. Throws on null
    /// arguments (treats them as programmer errors at the boundary).
    /// </summary>
    public static IReadOnlyList<AudienceTraceItem> Collect(
        IAudienceSimulator simulator,
        NarrativeGraph graph,
        IReadOnlyList<NarrativeState> trajectory,
        Guid narrativePlanId,
        Guid jobId)
    {
        ArgumentNullException.ThrowIfNull(simulator);
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(trajectory);
        if (narrativePlanId == Guid.Empty)
            throw new ArgumentException("NarrativePlanId is required.", nameof(narrativePlanId));

        if (trajectory.Count == 0) return Array.Empty<AudienceTraceItem>();

        var states = AudienceTrajectory.Replay(simulator, graph, trajectory);
        var items  = new AudienceTraceItem[states.Count];

        for (var i = 0; i < states.Count; i++)
        {
            var s    = states[i];
            var step = trajectory[i];
            items[i] = new AudienceTraceItem(
                NarrativePlanId:    narrativePlanId,
                JobId:              jobId,
                StepIndex:          i,
                CurrentTimeSeconds: step.CurrentTimeSeconds,
                Engagement:         s.Engagement,
                EmotionalResonance: s.EmotionalResonance,
                CognitiveLoad:      s.CognitiveLoad,
                Fatigue:            s.Fatigue,
                SimulatorName:      simulator.Name);
        }
        return items;
    }
}
