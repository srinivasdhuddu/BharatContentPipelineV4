// Phase A4 — Probe ffmpeg on PATH. Honest stateless, never throws.

using System;
using System.Diagnostics;

namespace SharedLibrary.Intelligence.Runtime.Mux.V1;

public static class FfmpegProbe
{
    public const string Ns = "cinema.rcos.runtime.mux.probe";

    public static string? TryGetVersionLine(string ffmpegExe = "ffmpeg", int timeoutMs = 5000)
    {
        if (string.IsNullOrWhiteSpace(ffmpegExe)) return null;
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = ffmpegExe,
                Arguments = "-version",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            using var p = Process.Start(psi);
            if (p is null) return null;
            // Drain stdout/stderr asynchronously BEFORE WaitForExit so the
            // child process is not blocked filling its pipe buffer. ffmpeg
            // -version prints many lines (configuration + libraries) which
            // is more than the default 4-8 KiB pipe will hold on Windows.
            var stdoutTask = p.StandardOutput.ReadToEndAsync();
            var stderrTask = p.StandardError.ReadToEndAsync();
            if (!p.WaitForExit(timeoutMs))
            {
                try { p.Kill(entireProcessTree: true); } catch { }
                return null;
            }
            if (p.ExitCode != 0) return null;
            string text;
            try { text = stdoutTask.GetAwaiter().GetResult() ?? string.Empty; }
            catch { text = string.Empty; }
            try { _ = stderrTask.GetAwaiter().GetResult(); } catch { }
            var lines = text.Split('\n', StringSplitOptions.RemoveEmptyEntries);
            if (lines.Length == 0) return null;
            return lines[0].Trim();
        }
        catch
        {
            return null;
        }
    }

    public static bool IsAvailable(string ffmpegExe = "ffmpeg") =>
        TryGetVersionLine(ffmpegExe) is not null;
}
