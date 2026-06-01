// RCOS-INFRA-4 (KAN-362) — Multi-pass cinematic compiler contracts.
//
// The multi-pass compiler is the deterministic pipeline that turns a
// SceneIntel (Script IR row) into a locked Performance IR row by running
// five ordered passes:
//
//   0. narrative-validation  — confirms the scene is internally consistent.
//   1. beats                 — IBeatFactory: SceneIntel → ordered Beats.
//   2. shots                 — IPerformanceCompiler: Beats + Style → Shots.
//   3. consistency           — Beat ⇆ Shot duration / FK / order checks.
//   4. audio-timing          — assigns per-shot audio-cue start/end seconds.
//   5. lock                  — canonical-JSON + Blake2b fingerprint of all
//                              prior pass outputs; gate before sealing.
//
// Every pass is pure: no clock, no randomness, no I/O. The orchestrator
// emits one signed CompilerPerformanceReceipt at the end carrying the
// fingerprint of every pass.
//
// Reason-trace namespace: cinema.compiler.<axis>

using System.Collections.Generic;
using SharedLibrary.Narrative.Performance;
using SharedLibrary.Narrative.Script;

namespace SharedLibrary.Narrative.Compiler;

/// <summary>
/// Caller-supplied request. All randomness flows through <see cref="Seed"/>;
/// the compiler itself is deterministic and has no other entropy source.
/// </summary>
/// <param name="JobId">Stable job id from the orchestrator.</param>
/// <param name="PlanId">Parent NarrativePlan id.</param>
/// <param name="Scene">Input Script-IR scene (must validate).</param>
/// <param name="StyleProfile">Style profile that drives emotion → shot mapping.</param>
/// <param name="Seed">Replay seed. Forwarded to receipt; passes are pure.</param>
public sealed record MultiPassCompileRequest(
    string JobId,
    string PlanId,
    SceneIntel Scene,
    StyleProfile StyleProfile,
    long Seed);

/// <summary>
/// One row of audio-cue timing derived from a <see cref="Shot"/>.
/// Pure data; the cue is descriptive only — actual audio rendering
/// is delegated to <c>ICinemaVoiceProvider</c> downstream.
/// </summary>
/// <param name="ShotId">FK to the parent shot.</param>
/// <param name="BeatId">FK to the parent beat.</param>
/// <param name="StartSeconds">Inclusive shot-relative start.</param>
/// <param name="EndSeconds">Exclusive shot-relative end (== StartSeconds + Shot.DurationSeconds).</param>
/// <param name="Kind">"dialogue", "ambience", "score", or "silence".</param>
/// <param name="Text">Dialogue line if Kind == dialogue; else empty.</param>
public sealed record AudioCue(
    string ShotId,
    string BeatId,
    int StartSeconds,
    int EndSeconds,
    string Kind,
    string Text);

/// <summary>
/// Full output of one multi-pass compile run. Pure data, fully replayable.
/// </summary>
public sealed record MultiPassCompileResult(
    string JobId,
    string PlanId,
    string SceneId,
    string StyleProfileName,
    long Seed,
    IReadOnlyList<Beat> Beats,
    IReadOnlyList<Shot> Shots,
    IReadOnlyList<AudioCue> AudioCues,
    int TotalDurationSeconds,
    string CompiledAtUtcIso,
    long DurationMs,
    // Per-pass fingerprints (Blake2b of canonical-JSON of pass output) for the receipt.
    IReadOnlyList<(string PassName, int Order, int InputCount, int OutputCount, string OutputDigestBlake2bHex, string Reason)> PassFingerprints);

/// <summary>
/// Orchestrator that runs the five passes. Implementations MUST be pure
/// (no I/O, no clock except the caller-supplied <c>nowUtc</c>, no randomness).
/// </summary>
public interface IMultiPassCinematicCompiler
{
    /// <summary>Compile a single scene through the full 5-pass pipeline.</summary>
    /// <param name="request">Compile request.</param>
    /// <param name="nowUtcIso">Caller-supplied UTC stamp (for replay determinism).</param>
    /// <param name="durationMs">Caller-supplied duration (the compiler does not call any clock).</param>
    MultiPassCompileResult Compile(MultiPassCompileRequest request, string nowUtcIso, long durationMs);
}
