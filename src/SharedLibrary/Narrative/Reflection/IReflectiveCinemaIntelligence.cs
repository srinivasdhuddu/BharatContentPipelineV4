// RCOS-L5.5 (KAN-366) — Reflective Cinema Intelligence (RCI) contracts.
//
// RCI is the deterministic pre-render quality reflector. It runs AFTER
// the multi-pass cinematic compiler has produced a sealed
// MultiPassCompileResult and BEFORE the Blender render path is invoked.
// It scores the locked Performance IR along four orthogonal axes and
// emits a verdict that gates render.
//
// Axes (each contributes up to 25 points → total 0-100):
//   1. emotion-honesty       — variety of distinct beat emotions
//   2. pacing                — variance in beat durations
//   3. climax                — presence of a high-intensity beat in last 33%
//   4. character-continuity  — every declared character appears in ≥1 beat
//
// Verdict thresholds:
//   score ≥ 75  → "pass"  (RenderAllowed = true)
//   60-74       → "warn"  (RenderAllowed = true, surfaced for human review)
//   < 60        → "fail"  (RenderAllowed = false, render gate blocks)
//
// The primitive is pure: no I/O, no clock, no randomness. All inputs are
// the MultiPassCompileResult plus the operator-supplied threshold and
// "now" stamp (forwarded into the receipt by the controller).
//
// Reason-trace namespace: cinema.rcos.reflect.<axis>

using System.Collections.Generic;
using SharedLibrary.Narrative.Compiler;

namespace SharedLibrary.Narrative.Reflection;

/// <summary>
/// One scored axis of the RCI report.
/// </summary>
/// <param name="Axis">Stable axis id (e.g. "emotion-honesty").</param>
/// <param name="Score">Points awarded for this axis, in [0, MaxScore].</param>
/// <param name="MaxScore">Maximum points this axis can award (always 25 in v1).</param>
/// <param name="Severity">"ok" (≥80% of max) | "warn" (≥40%) | "fail" (&lt;40%).</param>
/// <param name="Reason">Reason-trace string: <c>cinema.rcos.reflect.&lt;axis&gt;: &lt;evidence&gt;</c>.</param>
public sealed record ReflectionFinding(
    string Axis,
    int Score,
    int MaxScore,
    string Severity,
    string Reason);

/// <summary>
/// Full RCI report. Pure data; can be persisted, signed, replayed.
/// </summary>
/// <param name="JobId">FK to the originating compile run.</param>
/// <param name="PlanId">FK to the parent NarrativePlan.</param>
/// <param name="SceneId">FK to the Script-IR scene id.</param>
/// <param name="Seed">Replay seed forwarded from the compile request.</param>
/// <param name="TotalScore">Sum of axis scores, 0-100.</param>
/// <param name="Threshold">Operator-supplied gate threshold (default 60).</param>
/// <param name="Verdict">"pass" | "warn" | "fail".</param>
/// <param name="RenderAllowed">True iff TotalScore ≥ Threshold.</param>
/// <param name="Findings">Per-axis findings, fixed order: emotion-honesty, pacing, climax, character-continuity.</param>
public sealed record ReflectionReport(
    string JobId,
    string PlanId,
    string SceneId,
    long   Seed,
    int    TotalScore,
    int    Threshold,
    string Verdict,
    bool   RenderAllowed,
    IReadOnlyList<ReflectionFinding> Findings);

/// <summary>
/// Pure pre-render reflection engine. Implementations MUST be pure
/// (no I/O, no clock, no randomness).
/// </summary>
public interface IReflectiveCinemaIntelligence
{
    /// <summary>
    /// Reflect over a sealed multi-pass compile result and emit a scored,
    /// verdict-bearing report. <paramref name="threshold"/> ∈ [0,100].
    /// </summary>
    ReflectionReport Reflect(MultiPassCompileResult result, int threshold);
}
