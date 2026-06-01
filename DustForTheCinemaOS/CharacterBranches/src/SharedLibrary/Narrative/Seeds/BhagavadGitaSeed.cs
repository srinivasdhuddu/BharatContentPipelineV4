using SharedLibrary.Narrative.Graph;

namespace SharedLibrary.Narrative.Seeds;

/// <summary>
/// BNOS — Bhagavad Gita Chapter 2, Verse 47 worked example.
///
/// Three scenes: Arjuna laments → Krishna counsels → Arjuna resolves.
/// Same characters as the existing <c>IntelSeedData</c> (Krishna, Arjuna)
/// so commits 2+ can correlate the ENG with the <c>intel.CharacterIdentities</c>
/// rows already designed in ADR-0011.
///
/// Demonstrates the parallel-character pattern: scenes 1 and 2 run as a
/// SyncPoint pair (both characters present in scene 2 anchors them together),
/// followed by a sequential resolve.
/// </summary>
public static class BhagavadGitaSeed
{
    public const string CharacterKrishna = "krishna";
    public const string CharacterArjuna = "arjuna";

    public static NarrativeGraph Build()
    {
        var lament = NarrativeNode.Sequential(
            id: "scene1_arjuna_laments",
            phase: NarrativePhase.RisingConflict,
            durationSeconds: 240,
            emotion: "despair",
            CharacterArjuna);

        var counsel = new NarrativeNode(
            Id: "scene2_krishna_counsels",
            Type: NodeType.SyncPoint,
            Phase: NarrativePhase.Conflict,
            DurationSeconds: 360,
            Emotion: "teaching",
            Characters: new[] { CharacterKrishna, CharacterArjuna },
            Payload: NodePayload.Empty);

        var resolve = NarrativeNode.Sequential(
            id: "scene3_arjuna_resolves",
            phase: NarrativePhase.Resolution,
            durationSeconds: 180,
            emotion: "resolve",
            CharacterArjuna);

        var nodes = new[] { lament, counsel, resolve };
        var edges = new[]
        {
            new NarrativeEdge(lament.Id, counsel.Id, EdgeKind.Sequential, DependencyKind.Hard, "intervention"),
            new NarrativeEdge(counsel.Id, resolve.Id, EdgeKind.Sequential, DependencyKind.Hard, "transformation"),
        };

        return new NarrativeGraph(nodes, edges);
    }
}
