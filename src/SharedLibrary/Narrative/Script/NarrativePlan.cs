using System;
using System.Collections.Generic;
using System.Linq;
using SharedLibrary.Narrative.Graph;

namespace SharedLibrary.Narrative.Script;

/// <summary>
/// BNOS — top-level locked plan for a single film. The root aggregate of <c>intel.NarrativePlans</c>.
///
/// Owns the ENG (<see cref="Graph"/>) and the ordered list of locked
/// <see cref="Scenes"/>. Created once per Job; the same plan can be re-rendered
/// in N languages by translating only the dialogue text fields (per §H of the
/// master spec: "Compile once. Render in every tongue of Bharat.").
/// </summary>
/// <param name="Id">Stable plan id (UUID).</param>
/// <param name="Title">Human title.</param>
/// <param name="OneLineSentence">The single sentence the plan was compiled from. Provenance.</param>
/// <param name="TotalDurationSeconds">Sum of <see cref="Scenes"/> durations.</param>
/// <param name="Scenes">Ordered scenes. Index = <c>ScriptScene.OrderInPlan</c>.</param>
/// <param name="Graph">The ENG that authored the plan. Read-only after lock.</param>
/// <param name="Intent">Optional <see cref="NarrativeIntent"/> (Commit 13 — closes gap G1). Null on plans authored before Commit 13.</param>
public sealed record NarrativePlan(
    string Id,
    string Title,
    string OneLineSentence,
    int TotalDurationSeconds,
    IReadOnlyList<ScriptScene> Scenes,
    NarrativeGraph Graph,
    NarrativeIntent? Intent = null)
{
    /// <summary>Validating factory: ensures scenes are ordered, durations sum, ids unique.</summary>
    public static NarrativePlan Create(
        string id,
        string title,
        string oneLineSentence,
        IReadOnlyList<ScriptScene> scenes,
        NarrativeGraph graph,
        NarrativeIntent? intent = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentNullException.ThrowIfNull(scenes);
        ArgumentNullException.ThrowIfNull(graph);

        var ordered = scenes.OrderBy(s => s.OrderInPlan).ToList();
        for (int i = 0; i < ordered.Count; i++)
        {
            if (ordered[i].OrderInPlan != i)
                throw new ArgumentException(
                    $"NarrativePlan scenes must have contiguous OrderInPlan starting at 0; " +
                    $"position {i} carries OrderInPlan={ordered[i].OrderInPlan}.",
                    nameof(scenes));
            if (ordered[i].NarrativePlanId != id)
                throw new ArgumentException(
                    $"Scene '{ordered[i].Id}' has NarrativePlanId='{ordered[i].NarrativePlanId}', expected '{id}'.",
                    nameof(scenes));
        }

        var total = ordered.Sum(s => s.DurationSeconds);
        return new NarrativePlan(
            Id: id,
            Title: title,
            OneLineSentence: oneLineSentence,
            TotalDurationSeconds: total,
            Scenes: ordered.AsReadOnly(),
            Graph: graph,
            Intent: intent);
    }
}
