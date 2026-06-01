using System.Collections.Generic;
using SharedLibrary.Narrative.Graph;

namespace SharedLibrary.Narrative.Script;

/// <summary>
/// BNOS Layer 5 — locked scene metadata, persisted in <c>intel.ScriptScenes</c>.
///
/// One <c>ScriptScene</c> corresponds to exactly one <c>NarrativeNode</c> from
/// the ENG. The scene carries its own duration, phase, characters, and a
/// deterministic <see cref="Beats"/> list — the rows of the Script IR.
/// </summary>
/// <param name="Id">Stable scene id. Unique within the <see cref="NarrativePlan"/>.</param>
/// <param name="NarrativePlanId">Owning plan id.</param>
/// <param name="OrderInPlan">0-based position within the plan.</param>
/// <param name="Title">Human-readable title.</param>
/// <param name="DurationSeconds">Wall-clock duration. Must equal sum of beat durations (modulo zero-padding for transitions).</param>
/// <param name="Phase">Story phase carried from the ENG node.</param>
/// <param name="Emotion">Dominant emotion label.</param>
/// <param name="CharacterIds">Stable ids of characters present.</param>
/// <param name="Beats">Deterministically-produced beats from <see cref="IBeatFactory"/>.</param>
/// <param name="NarrativeNodeId">FK back to the ENG node that authored the scene.</param>
public sealed record ScriptScene(
    string Id,
    string NarrativePlanId,
    int OrderInPlan,
    string Title,
    int DurationSeconds,
    NarrativePhase Phase,
    string Emotion,
    IReadOnlyList<string> CharacterIds,
    IReadOnlyList<Beat> Beats,
    string? NarrativeNodeId);
