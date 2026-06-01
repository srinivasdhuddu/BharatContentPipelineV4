using System.Collections.Generic;
using SharedLibrary.Narrative.Graph;

namespace SharedLibrary.Narrative.Script;

/// <summary>
/// BNOS Layer 5 — input record fed to <see cref="IBeatFactory.FromScene(SceneIntel)"/>.
///
/// This is the upstream contract the ScriptService produces (Commit 7) — the
/// Narrative VM hands ScriptService a NarrativeNode, ScriptService asks an LLM
/// to expand it into a scene with raw script text, then hands the result back
/// here as a <c>SceneIntel</c>. The factory then deterministically chunks the
/// raw text into <see cref="Beat"/>s — no LLM, no randomness.
/// </summary>
/// <param name="Id">Stable scene id (e.g. "scene_3_storm").</param>
/// <param name="Title">Human-readable scene title.</param>
/// <param name="DurationSeconds">Scene wall-clock duration. Must equal the source NarrativeNode duration.</param>
/// <param name="Phase">Story phase carried forward from the ENG node.</param>
/// <param name="Emotion">Default emotion label for beats that don't carry their own.</param>
/// <param name="Characters">Stable ids of characters present in this scene.</param>
/// <param name="RawScriptText">Free-form scene text. The factory parses this into beats.</param>
/// <param name="NarrativeNodeId">Optional FK back to the ENG <c>NarrativeNode</c>.</param>
public sealed record SceneIntel(
    string Id,
    string Title,
    int DurationSeconds,
    NarrativePhase Phase,
    string Emotion,
    IReadOnlyList<string> Characters,
    string RawScriptText,
    string? NarrativeNodeId = null);
