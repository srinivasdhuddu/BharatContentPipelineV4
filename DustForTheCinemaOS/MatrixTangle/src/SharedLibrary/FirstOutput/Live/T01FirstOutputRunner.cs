// P2.10 — LIVE half of the T01 first-output orchestration.
// Walks the deterministic plan from `T01FirstOutputMatrix.Plan()`
// in lock-step:
//   1. assert gate PASS (else halt)
//   2. for each of the 5 shots: BlenderSubprocessDriver.Invoke
//   3. mux via FfmpegConcatMuxDriver.Invoke
//
// NOT in Vow-11 charter — namespace contains `Live`. Tests under
// `IntegrationTests.FirstOutput.Live` skip silently when the env
// guard is not set.
//
// Env gates (operator runbook):
//   RUN_REAL_T01=1
//   BCP_BLENDER_EXE=<absolute path to blender 5.1>
//   BCP_FFMPEG_EXE=<absolute path to ffmpeg>
//
// Reason-trace Ns: cinema.phase2.t01-first-output.live.
//
// HONEST DEFERRAL (Vow-12):
//   • No per-shot retry. First failure halts orchestration.
//   • No GPU scheduling, no licence checks (those live in P2.9).
//   • Final-output bytes-hash NOT pinned in the charter receipt;
//     first live run on Blender-equipped box ESTABLISHES it.

using System;
using System.Collections.Generic;
using System.IO;
using SharedLibrary.RenderDispatch.Live;
using SharedLibrary.StoryBundle.Live;

namespace SharedLibrary.FirstOutput.Live;

/// <summary>P2.10 Live — observable outcome of one shot step.</summary>
public sealed record T01ShotStepResult(
    string                  ShotKey,
    BlenderSubprocessResult Result);

/// <summary>P2.10 Live — observable outcome of full T01 end-to-end.</summary>
public sealed record T01FirstOutputRunResult(
    bool                          GatePass,
    IReadOnlyList<T01ShotStepResult> ShotResults,
    FfmpegConcatMuxResult?        MuxResult,
    bool                          Success,
    string                        Reason);

/// <summary>
/// P2.10 LIVE — env-gated end-to-end runner. NOT in Vow-11 charter.
/// </summary>
public static class T01FirstOutputRunner
{
    public const string Ns = "cinema.phase2.t01-first-output.live";

    public const string EnvFlag       = "RUN_REAL_T01";
    public const string EnvBlenderExe = "BCP_BLENDER_EXE";
    public const string EnvFfmpegExe  = "BCP_FFMPEG_EXE";

    /// <summary>
    /// Walk the T01 first-output plan end-to-end. Caller supplies
    /// absolute paths to blender + ffmpeg and the repo root.
    /// </summary>
    public static T01FirstOutputRunResult Invoke(
        string   blenderExeAbsPath,
        string   ffmpegExeAbsPath,
        string   repoRootAbsPath,
        TimeSpan perStepTimeout)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(blenderExeAbsPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(ffmpegExeAbsPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(repoRootAbsPath);
        if (!File.Exists(blenderExeAbsPath))
            throw new FileNotFoundException(Ns + "|blender-not-found|" + blenderExeAbsPath);
        if (!File.Exists(ffmpegExeAbsPath))
            throw new FileNotFoundException(Ns + "|ffmpeg-not-found|"  + ffmpegExeAbsPath);

        var plan = T01FirstOutputMatrix.Plan();

        // ---- Step 1: gate ----
        if (!plan.GatePublishAllowed)
        {
            return new T01FirstOutputRunResult(
                GatePass:    false,
                ShotResults: Array.Empty<T01ShotStepResult>(),
                MuxResult:   null,
                Success:     false,
                Reason:      Ns + "|gate-blocked|story=T01");
        }

        // ---- Step 2: per-shot blender renders ----
        var shotResults = new List<T01ShotStepResult>(plan.PerShotDispatchPlans.Length);
        foreach (var shot in plan.PerShotDispatchPlans)
        {
            var r = BlenderSubprocessDriver.Invoke(
                shot, blenderExeAbsPath, repoRootAbsPath, perStepTimeout);
            shotResults.Add(new T01ShotStepResult(shot.ShotKey, r));
            if (!r.Success)
            {
                return new T01FirstOutputRunResult(
                    GatePass:    true,
                    ShotResults: shotResults,
                    MuxResult:   null,
                    Success:     false,
                    Reason:      Ns + "|shot-failed|shot=" + shot.ShotKey
                                   + "|exit=" + r.ExitCode);
            }
        }

        // ---- Step 3: ffmpeg concat mux ----
        var bundle = SharedLibrary.StoryBundle.StoryOutputBundleMatrix.Plan(plan.StoryId);
        var mux    = FfmpegConcatMuxDriver.Invoke(
            bundle, ffmpegExeAbsPath, repoRootAbsPath, perStepTimeout);

        bool ok = mux.Success;
        return new T01FirstOutputRunResult(
            GatePass:    true,
            ShotResults: shotResults,
            MuxResult:   mux,
            Success:     ok,
            Reason:      Ns + "|story=T01|gate=pass|shots="
                          + shotResults.Count + "|mux=" + (ok ? "ok" : "fail"));
    }
}
