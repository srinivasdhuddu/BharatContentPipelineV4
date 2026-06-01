using SharedLibrary.Narrative.Graph;

namespace SharedLibrary.Narrative.Seeds;

/// <summary>
/// BNOS — the canonical worked example from "Script Lab 2 research.docx".
///
/// Sentence: <c>"A fisherman lost at sea fights to survive a deadly storm."</c>
/// 5 nodes, 30-min total duration, single character (<c>fisherman</c>),
/// arc <c>calm → unease → fear → desperation → resolve</c>.
///
/// Expected behaviour after running through <c>NarrativeVm</c>:
/// <list type="bullet">
///   <item>5 trajectory states, one per slot.</item>
///   <item>Tension peaks at the storm node (Conflict phase) at ≥ 0.6.</item>
///   <item>Fisherman's stress crosses <see cref="State.CharacterState.DesperationThreshold"/> by the resolution node, flipping emotion to "desperation".</item>
///   <item>Total elapsed time = 1800 seconds.</item>
/// </list>
/// </summary>
public static class FishermanStormSeed
{
    public const string CharacterFisherman = "fisherman";

    public static NarrativeGraph Build()
    {
        var setup = NarrativeNode.Sequential(
            id: "setup_dawn",
            phase: NarrativePhase.Setup,
            durationSeconds: 360,
            emotion: "calm",
            CharacterFisherman);

        var rising = NarrativeNode.Sequential(
            id: "rising_seas_turn",
            phase: NarrativePhase.RisingConflict,
            durationSeconds: 360,
            emotion: "unease",
            CharacterFisherman);

        var conflict = NarrativeNode.Sequential(
            id: "conflict_storm",
            phase: NarrativePhase.Conflict,
            durationSeconds: 540,
            emotion: "fear",
            CharacterFisherman);

        var peak = NarrativeNode.Sequential(
            id: "peak_capsize",
            phase: NarrativePhase.Peak,
            durationSeconds: 240,
            emotion: "desperation",
            CharacterFisherman);

        var resolution = NarrativeNode.Sequential(
            id: "resolution_dawn",
            phase: NarrativePhase.Resolution,
            durationSeconds: 300,
            emotion: "resolve",
            CharacterFisherman);

        var nodes = new[] { setup, rising, conflict, peak, resolution };
        var edges = new[]
        {
            new NarrativeEdge(setup.Id, rising.Id, EdgeKind.Sequential, DependencyKind.Hard, "escalation"),
            new NarrativeEdge(rising.Id, conflict.Id, EdgeKind.Sequential, DependencyKind.Hard, "escalation"),
            new NarrativeEdge(conflict.Id, peak.Id, EdgeKind.Sequential, DependencyKind.Hard, "climax"),
            new NarrativeEdge(peak.Id, resolution.Id, EdgeKind.Sequential, DependencyKind.Hard, "release"),
        };

        return new NarrativeGraph(nodes, edges);
    }

    /// <summary>
    /// The collapsed variant — same as <see cref="Build"/> but with the
    /// <c>conflict_storm</c> node removed and the rising→peak edge re-routed.
    /// Used by the validator tests to prove "tension collapse" detection.
    /// </summary>
    public static NarrativeGraph BuildCollapsed()
    {
        var setup = NarrativeNode.Sequential(
            id: "setup_dawn",
            phase: NarrativePhase.Setup,
            durationSeconds: 360,
            emotion: "calm",
            CharacterFisherman);

        var rising = NarrativeNode.Sequential(
            id: "rising_seas_turn",
            phase: NarrativePhase.RisingConflict,
            durationSeconds: 360,
            emotion: "unease",
            CharacterFisherman);

        // Inject a long flat "Setup" node where the conflict belonged — this is
        // the textbook "mid-story tension collapse" failure mode the validator detects.
        var flatStretch = NarrativeNode.Sequential(
            id: "flat_uneventful_drift",
            phase: NarrativePhase.Setup, // intentional misalignment with Conflict
            durationSeconds: 540,
            emotion: "calm",
            CharacterFisherman);

        var resolution = NarrativeNode.Sequential(
            id: "resolution_dawn",
            phase: NarrativePhase.Resolution,
            durationSeconds: 540,
            emotion: "resolve",
            CharacterFisherman);

        var nodes = new[] { setup, rising, flatStretch, resolution };
        var edges = new[]
        {
            new NarrativeEdge(setup.Id, rising.Id),
            new NarrativeEdge(rising.Id, flatStretch.Id),
            new NarrativeEdge(flatStretch.Id, resolution.Id),
        };

        return new NarrativeGraph(nodes, edges);
    }
}
