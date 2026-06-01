// P2.7 — Live half. Real `System.Diagnostics.Process` Blender 5.1
// subprocess driver consuming a signed
// `BlenderShotDispatchPlan`. The argv canonical string from the
// plan is split on '|' and passed verbatim to the spawned process.
//
// This file lives in `SharedLibrary/RenderDispatch/Live/`. Vow-11
// charter filter excludes any FullyQualifiedName containing `Live`,
// so this driver does NOT execute under the slice or charter test
// runs. It is gated on env `RUN_REAL_BLENDER=1` by its companion
// Live test suite.
//
// HONEST DEFERRAL (Vow-12):
//   • Render output bytes are NOT verified against a charter-pinned
//     expected content-hash here. First live execution on the
//     Blender-equipped box ESTABLISHES the hash; a future sub-item
//     can promote that hash into the manifest.
//   • This driver is intentionally minimal: it spawns blender,
//     waits, captures stdout/stderr/exit code, and asserts the
//     declared output file exists post-run. No retry, no GPU
//     scheduling, no licence checks here (those live in P2.9).

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using SharedLibrary.RenderDispatch;

namespace SharedLibrary.RenderDispatch.Live;

/// <summary>P2.7 Live — result of one Blender subprocess invocation.</summary>
public sealed record BlenderSubprocessResult(
    string ShotKey,
    int    ExitCode,
    bool   Success,
    string OutputAbsPath,
    bool   OutputExists,
    long   OutputBytes,
    string StdOutTail,
    string StdErrTail,
    string Reason);

/// <summary>
/// P2.7 Live — Pure stateless driver. NOT in Vow-11 charter.
/// </summary>
public static class BlenderSubprocessDriver
{
    public const string Ns = "cinema.phase2.render-dispatch.live";

    private const int StdTailCharCap = 2048;

    /// <summary>
    /// Invoke Blender for one dispatch plan. Caller must have already
    /// resolved the absolute path to the blender executable and the
    /// absolute path to the repo root.
    /// </summary>
    public static BlenderSubprocessResult Invoke(
        BlenderShotDispatchPlan plan,
        string                  blenderExeAbsPath,
        string                  repoRootAbsPath,
        TimeSpan                timeout)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(blenderExeAbsPath);
        ArgumentNullException.ThrowIfNull(repoRootAbsPath);
        if (!File.Exists(blenderExeAbsPath))
            throw new FileNotFoundException(Ns + "|blender-exe-missing|path=" + blenderExeAbsPath);
        if (!Directory.Exists(repoRootAbsPath))
            throw new DirectoryNotFoundException(Ns + "|repo-root-missing|path=" + repoRootAbsPath);

        // Split argv canonical on '|'. First token is "blender" — replace
        // with absolute exe path. Remaining tokens become process args.
        string[] tokens = plan.ArgvCanonical.Split('|');
        if (tokens.Length < 5 || tokens[0] != BlenderShotDispatchMatrix.BlenderExe)
            throw new InvalidOperationException(
                Ns + "|argv-malformed|shot=" + plan.ShotKey);

        string outAbs = Path.GetFullPath(Path.Combine(repoRootAbsPath, plan.OutputRelPath));
        Directory.CreateDirectory(Path.GetDirectoryName(outAbs)!);

        var psi = new ProcessStartInfo
        {
            FileName               = blenderExeAbsPath,
            WorkingDirectory       = repoRootAbsPath,
            RedirectStandardOutput = true,
            RedirectStandardError  = true,
            UseShellExecute        = false,
            CreateNoWindow         = true,
        };
        for (int i = 1; i < tokens.Length; i++)
            psi.ArgumentList.Add(tokens[i]);

        var stdOut = new StringBuilder();
        var stdErr = new StringBuilder();

        using var proc = new Process { StartInfo = psi };
        proc.OutputDataReceived += (_, ev) => { if (ev.Data is not null) stdOut.AppendLine(ev.Data); };
        proc.ErrorDataReceived  += (_, ev) => { if (ev.Data is not null) stdErr.AppendLine(ev.Data); };

        if (!proc.Start())
            throw new InvalidOperationException(Ns + "|process-start-failed|shot=" + plan.ShotKey);

        proc.BeginOutputReadLine();
        proc.BeginErrorReadLine();

        bool exited = proc.WaitForExit((int)Math.Min(int.MaxValue, timeout.TotalMilliseconds));
        if (!exited)
        {
            try { proc.Kill(entireProcessTree: true); } catch { /* swallow */ }
            return new BlenderSubprocessResult(
                ShotKey:       plan.ShotKey,
                ExitCode:      -1,
                Success:       false,
                OutputAbsPath: outAbs,
                OutputExists:  false,
                OutputBytes:   0,
                StdOutTail:    Tail(stdOut),
                StdErrTail:    Tail(stdErr),
                Reason:        Ns + "|timeout|shot=" + plan.ShotKey
                                  + "|timeoutMs=" + (long)timeout.TotalMilliseconds);
        }

        int  code        = proc.ExitCode;
        bool outExists   = File.Exists(outAbs);
        long outBytes    = outExists ? new FileInfo(outAbs).Length : 0L;
        bool success     = code == 0 && outExists && outBytes > 0;
        string reason    = Ns + "|invoke|shot=" + plan.ShotKey
                              + "|exit=" + code
                              + "|outExists=" + outExists
                              + "|outBytes=" + outBytes;
        return new BlenderSubprocessResult(
            ShotKey:       plan.ShotKey,
            ExitCode:      code,
            Success:       success,
            OutputAbsPath: outAbs,
            OutputExists:  outExists,
            OutputBytes:   outBytes,
            StdOutTail:    Tail(stdOut),
            StdErrTail:    Tail(stdErr),
            Reason:        reason);
    }

    private static string Tail(StringBuilder sb)
    {
        if (sb.Length <= StdTailCharCap) return sb.ToString();
        return sb.ToString(sb.Length - StdTailCharCap, StdTailCharCap);
    }
}
