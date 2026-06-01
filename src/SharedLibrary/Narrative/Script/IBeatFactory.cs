using System.Collections.Generic;

namespace SharedLibrary.Narrative.Script;

/// <summary>
/// BNOS Layer 5 — produces <see cref="Beat"/>s from a <see cref="SceneIntel"/>.
///
/// Implementations MUST be deterministic — same input ⇒ byte-identical Beat list.
/// No LLM, no clock, no randomness, no I/O.
/// </summary>
public interface IBeatFactory
{
    /// <summary>Chunks the scene's raw script text into ordered beats.</summary>
    /// <param name="scene">The locked scene (must have non-empty <c>RawScriptText</c>).</param>
    /// <returns>Ordered beats whose durations sum to <c>scene.DurationSeconds</c>.</returns>
    IReadOnlyList<Beat> FromScene(SceneIntel scene);
}
