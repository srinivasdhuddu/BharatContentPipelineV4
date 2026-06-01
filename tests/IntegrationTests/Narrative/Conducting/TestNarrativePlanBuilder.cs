using System.Collections.Generic;
using System.Collections.Immutable;
using SharedLibrary.Narrative.Graph;
using SharedLibrary.Narrative.Script;

namespace IntegrationTests.Narrative.Conducting;

/// <summary>
/// Test fixture builder — assembles a minimal but valid <see cref="NarrativePlan"/>
/// with two scenes, two beats per scene (one Visual + one Dialogue), and a
/// linear ENG with two nodes connected by a Sequential/Hard edge.
///
/// Used by the Cinematic Conductor tests (Commit 7) to feed the chokepoint
/// without dragging in the full ScriptService stack.
/// </summary>
internal static class TestNarrativePlanBuilder
{
    public static NarrativePlan Linear(string planId)
    {
        var n0 = new NarrativeNode(
            Id: "n_0",
            Type: NodeType.Linear,
            Phase: NarrativePhase.Setup,
            DurationSeconds: 5,
            Emotion: "calm",
            Characters: ImmutableArray.Create("hero"),
            Payload: NodePayload.Empty);
        var n1 = new NarrativeNode(
            Id: "n_1",
            Type: NodeType.Linear,
            Phase: NarrativePhase.Peak,
            DurationSeconds: 5,
            Emotion: "fear",
            Characters: ImmutableArray.Create("hero"),
            Payload: NodePayload.Empty);
        var graph = new NarrativeGraph(
            new[] { n0, n1 },
            new[] { new NarrativeEdge("n_0", "n_1", EdgeKind.Sequential, DependencyKind.Hard) });

        var s0 = new ScriptScene(
            Id: "scene_0",
            NarrativePlanId: planId,
            OrderInPlan: 0,
            Title: "Setup",
            DurationSeconds: 5,
            Phase: NarrativePhase.Setup,
            Emotion: "calm",
            CharacterIds: ImmutableArray.Create("hero"),
            Beats: System.Array.Empty<Beat>(),
            NarrativeNodeId: "n_0");
        var s1 = new ScriptScene(
            Id: "scene_1",
            NarrativePlanId: planId,
            OrderInPlan: 1,
            Title: "Climax",
            DurationSeconds: 5,
            Phase: NarrativePhase.Peak,
            Emotion: "fear",
            CharacterIds: ImmutableArray.Create("hero"),
            Beats: System.Array.Empty<Beat>(),
            NarrativeNodeId: "n_1");

        return NarrativePlan.Create(planId, "Test Plan", "A hero faces a storm.", new[] { s0, s1 }, graph);
    }

    public static IReadOnlyList<Beat> SimpleBeats() =>
        new[]
        {
            new Beat(
                Id: "b_0",
                SceneId: "scene_0",
                OrderInScene: 0,
                Kind: BeatKind.Visual,
                DurationSeconds: 3,
                Emotion: "calm",
                CharacterIds: ImmutableArray.Create("hero"),
                DialogueText: null,
                ActionDescription: null,
                VisualDescription: "wide shot of plains",
                NarrativeNodeId: "n_0"),
            new Beat(
                Id: "b_1",
                SceneId: "scene_1",
                OrderInScene: 0,
                Kind: BeatKind.Dialogue,
                DurationSeconds: 5,
                Emotion: "fear",
                CharacterIds: ImmutableArray.Create("hero"),
                DialogueText: "Run!",
                ActionDescription: null,
                VisualDescription: null,
                NarrativeNodeId: "n_1"),
        };
}
