// P2.8 — Live half of the per-story output bundle composer.
// Excluded from Vow-11 charter by the `Live` namespace suffix.
// Spawns the real `ffmpeg` subprocess via the canonical concat-
// demuxer argv pinned by `StoryOutputBundleMatrix`. Writes the
// canonical concat-list file, then invokes ffmpeg. Env-gated by
// the operator runbook (RUN_REAL_MUX=1 + BCP_FFMPEG_EXE absolute).
// Reason-trace Ns: cinema.phase2.story-bundle.live.

using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using SharedLibrary.StoryBundle;

namespace SharedLibrary.StoryBundle.Live;

/// <summary>P2.8 — observable outcome of one live ffmpeg concat mux.</summary>
public sealed record FfmpegConcatMuxResult(
    string StoryId,
    int    ExitCode,
    bool   Success,
    string FinalOutputAbsPath,
    bool   FinalOutputExists,
    long   FinalOutputBytes,
    string StdOutTail,
    string StdErrTail,
    string Reason);

/// <summary>
/// P2.8 LIVE — env-gated ffmpeg subprocess driver. NOT in Vow-11
/// charter. Tests under `IntegrationTests.StoryBundle.Live` silently
/// skip when `RUN_REAL_MUX` is not set.
/// </summary>
public static class FfmpegConcatMuxDriver
{
    public const string Ns           = "cinema.phase2.story-bundle.live";
    private const int   StdTailChars = 2048;

    /// <summary>
    /// Invoke ffmpeg for one story bundle plan. Writes the canonical
    /// concat-list file to <paramref name="repoRootAbsPath"/> relative
    /// to <c>plan.ConcatListRelPath</c>, then spawns the ffmpeg
    /// process via <c>ArgumentList</c> (no shell). Asserts the final
    /// output file exists on success.
    /// </summary>
    public static FfmpegConcatMuxResult Invoke(
        StoryOutputBundlePlan plan,
        string                ffmpegExeAbsPath,
        string                repoRootAbsPath,
        TimeSpan              timeout)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentException.ThrowIfNullOrWhiteSpace(ffmpegExeAbsPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(repoRootAbsPath);
        if (!File.Exists(ffmpegExeAbsPath))
            throw new FileNotFoundException(Ns + "|ffmpeg-not-found|" + ffmpegExeAbsPath, ffmpegExeAbsPath);

        // ── Materialise the concat-list file deterministically ──
        // ffmpeg's concat demuxer resolves `file '...'` entries
        // RELATIVE TO THE CONCAT LIST FILE's directory, not the
        // process working directory. The canonical content (which
        // the P2.8 contract hashes) carries repo-relative paths
        // ("renders/<story>/shot_NN.mp4"). To produce a runnable
        // on-disk concat list without disturbing the canonical
        // content/argv, rewrite each entry to its absolute form
        // when materialising the FILE only.
        string concatAbs = Path.Combine(repoRootAbsPath, plan.ConcatListRelPath
            .Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(concatAbs)!);
        string canonicalConcat = StoryOutputBundleMatrix.BuildConcatListContent(plan.StoryId);
        var concatSb = new StringBuilder();
        foreach (var line in canonicalConcat.Split('\n'))
        {
            if (line.Length == 0) continue;
            // Expected line shape: file '<relpath>'
            const string prefix = "file '";
            const string suffix = "'";
            if (line.StartsWith(prefix, StringComparison.Ordinal) &&
                line.EndsWith(suffix,  StringComparison.Ordinal))
            {
                string rel = line.Substring(prefix.Length,
                    line.Length - prefix.Length - suffix.Length);
                string abs = Path.GetFullPath(Path.Combine(
                    repoRootAbsPath, rel.Replace('/', Path.DirectorySeparatorChar)));
                // Forward slashes are ffmpeg-safe on Windows and avoid
                // backslash-escape ambiguity inside single quotes.
                concatSb.Append("file '").Append(abs.Replace('\\', '/')).Append("'\n");
            }
            else
            {
                concatSb.Append(line).Append('\n');
            }
        }
        File.WriteAllText(concatAbs, concatSb.ToString(),
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

        // ── Reconstruct argv from canonical, swapping `ffmpeg` token ──
        var tokens = plan.FfmpegArgvCanonical.Split('|');
        if (tokens.Length == 0 || !string.Equals(tokens[0],
                StoryOutputBundleMatrix.FfmpegExe, StringComparison.Ordinal))
            throw new InvalidOperationException(
                Ns + "|argv-canonical-bad-prefix|" + plan.FfmpegArgvCanonical);

        string finalAbs = Path.Combine(repoRootAbsPath, plan.FinalOutputRelPath
            .Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(finalAbs)!);

        var psi = new ProcessStartInfo
        {
            FileName               = ffmpegExeAbsPath,
            WorkingDirectory       = repoRootAbsPath,
            RedirectStandardError  = true,
            RedirectStandardOutput = true,
            UseShellExecute        = false,
            CreateNoWindow         = true,
        };
        for (int i = 1; i < tokens.Length; i++)
        {
            // Materialise the concat-list and final-output paths to
            // absolute, leave other tokens as-is.
            if (string.Equals(tokens[i], plan.ConcatListRelPath, StringComparison.Ordinal))
                psi.ArgumentList.Add(concatAbs);
            else if (string.Equals(tokens[i], plan.FinalOutputRelPath, StringComparison.Ordinal))
                psi.ArgumentList.Add(finalAbs);
            else
                psi.ArgumentList.Add(tokens[i]);
        }

        var stdOut = new StringBuilder();
        var stdErr = new StringBuilder();
        using var proc = new Process { StartInfo = psi, EnableRaisingEvents = false };
        proc.OutputDataReceived += (_, e) => { if (e.Data != null) stdOut.AppendLine(e.Data); };
        proc.ErrorDataReceived  += (_, e) => { if (e.Data != null) stdErr.AppendLine(e.Data); };
        proc.Start();
        proc.BeginOutputReadLine();
        proc.BeginErrorReadLine();

        bool exited = proc.WaitForExit((int)timeout.TotalMilliseconds);
        if (!exited)
        {
            try { proc.Kill(entireProcessTree: true); } catch { /* ignore */ }
            return new FfmpegConcatMuxResult(
                StoryId:            plan.StoryId,
                ExitCode:           -1,
                Success:            false,
                FinalOutputAbsPath: finalAbs,
                FinalOutputExists:  File.Exists(finalAbs),
                FinalOutputBytes:   File.Exists(finalAbs) ? new FileInfo(finalAbs).Length : 0L,
                StdOutTail:         Tail(stdOut.ToString()),
                StdErrTail:         Tail(stdErr.ToString()),
                Reason:             Ns + "|timeout|story=" + plan.StoryId);
        }

        bool exists = File.Exists(finalAbs);
        long bytes  = exists ? new FileInfo(finalAbs).Length : 0L;
        bool ok     = proc.ExitCode == 0 && exists && bytes > 0;
        return new FfmpegConcatMuxResult(
            StoryId:            plan.StoryId,
            ExitCode:           proc.ExitCode,
            Success:            ok,
            FinalOutputAbsPath: finalAbs,
            FinalOutputExists:  exists,
            FinalOutputBytes:   bytes,
            StdOutTail:         Tail(stdOut.ToString()),
            StdErrTail:         Tail(stdErr.ToString()),
            Reason:             Ns
                                + "|story=" + plan.StoryId
                                + "|exit="  + proc.ExitCode.ToString(System.Globalization.CultureInfo.InvariantCulture)
                                + "|exists=" + (exists ? "1" : "0")
                                + "|bytes="  + bytes.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }

    private static string Tail(string s)
    {
        if (string.IsNullOrEmpty(s)) return string.Empty;
        return s.Length <= StdTailChars ? s : s[^StdTailChars..];
    }
}
