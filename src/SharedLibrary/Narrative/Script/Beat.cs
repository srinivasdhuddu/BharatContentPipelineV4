using System.Collections.Generic;
using System.Collections.Immutable;

namespace SharedLibrary.Narrative.Script;

/// <summary>
/// BNOS Layer 5 — atomic narrative unit.
///
/// A <c>Beat</c> is the row of the Script IR. It is the smallest unit that
/// downstream layers (Performance Engine in Commit 4, Conversation Engine in
/// Commit 5, Audio Pipeline in Commit 6) can plan against. Beats are produced
/// deterministically from <see cref="ScriptScene"/>s by the
/// <see cref="IBeatFactory"/>.
/// </summary>
/// <remarks>
/// All references are by stable string id, NOT by object reference, so a Beat
/// can be hashed, persisted, replayed, and re-loaded without graph rehydration.
/// </remarks>
/// <param name="Id">Stable id (e.g. "scene_2_beat_4"). Unique within a NarrativePlan.</param>
/// <param name="SceneId">Id of the parent <see cref="ScriptScene"/>.</param>
/// <param name="OrderInScene">0-based position within the scene's beat list.</param>
/// <param name="Kind">Visual / Dialogue / Action / Transition / Establishing.</param>
/// <param name="DurationSeconds">Wall-clock duration of this beat. Must be &gt; 0.</param>
/// <param name="Emotion">Lower-cased emotion label inherited from the scene unless overridden.</param>
/// <param name="CharacterIds">Stable ids of characters active during this beat. Empty for transitions/establishing.</param>
/// <param name="DialogueText">Set when <see cref="Kind"/> = Dialogue; else null.</param>
/// <param name="ActionDescription">Set when <see cref="Kind"/> = Action; else null.</param>
/// <param name="VisualDescription">Set for Visual / Establishing / Transition; else null.</param>
/// <param name="NarrativeNodeId">Optional FK back to the ENG <c>NarrativeNode</c> that authored this scene.</param>
public sealed record Beat(
    string Id,
    string SceneId,
    int OrderInScene,
    BeatKind Kind,
    int DurationSeconds,
    string Emotion,
    IReadOnlyList<string> CharacterIds,
    string? DialogueText,
    string? ActionDescription,
    string? VisualDescription,
    string? NarrativeNodeId)
{
    /// <summary>Convenience factory for a single-character dialogue beat.</summary>
    public static Beat Dialogue(
        string id,
        string sceneId,
        int orderInScene,
        int durationSeconds,
        string emotion,
        string speakerCharacterId,
        string text,
        string? narrativeNodeId = null) =>
        new(
            Id: id,
            SceneId: sceneId,
            OrderInScene: orderInScene,
            Kind: BeatKind.Dialogue,
            DurationSeconds: durationSeconds,
            Emotion: emotion,
            CharacterIds: ImmutableArray.Create(speakerCharacterId),
            DialogueText: text,
            ActionDescription: null,
            VisualDescription: null,
            NarrativeNodeId: narrativeNodeId);

    /// <summary>Convenience factory for an establishing visual beat (no characters).</summary>
    public static Beat Establishing(
        string id,
        string sceneId,
        int orderInScene,
        int durationSeconds,
        string emotion,
        string visualDescription,
        string? narrativeNodeId = null) =>
        new(
            Id: id,
            SceneId: sceneId,
            OrderInScene: orderInScene,
            Kind: BeatKind.Establishing,
            DurationSeconds: durationSeconds,
            Emotion: emotion,
            CharacterIds: ImmutableArray<string>.Empty,
            DialogueText: null,
            ActionDescription: null,
            VisualDescription: visualDescription,
            NarrativeNodeId: narrativeNodeId);
}
