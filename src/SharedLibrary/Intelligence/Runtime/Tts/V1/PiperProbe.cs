// Phase A3 — Probe Piper TTS on PATH.
//
// Pure stateless. Returns the first non-empty stdout/stderr line from
// `piper --version` (or `piper --help` on older builds), or null when
// piper is not installed / errors out. Never throws.

using System;
using System.Diagnostics;

namespace SharedLibrary.Intelligence.Runtime.Tts.V1;

public static class PiperProbe
{
    public const string Ns = "cinema.rcos.runtime.tts.probe";

    public static string? TryGetVersionLine(string piperExe = "piper", int timeoutMs = 5000)
    {
        if (string.IsNullOrWhiteSpace(piperExe)) return null;
        // Try --version, then fall back to --help (older piper builds print version on help).
        foreach (var arg in new[] { "--version", "--help" })
        {
            var line = ProbeOnce(piperExe, arg, timeoutMs);
            if (!string.IsNullOrWhiteSpace(line)) return line;
        }
        return null;
    }

    private static string? ProbeOnce(string exe, string arg, int timeoutMs)
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = exe,
                Arguments = arg,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            using var p = Process.Start(psi);
            if (p is null) return null;
            // Drain pipes async before WaitForExit (charter: avoid Process pipe deadlock).
            var stdoutTask = p.StandardOutput.ReadToEndAsync();
            var stderrTask = p.StandardError.ReadToEndAsync();
            if (!p.WaitForExit(timeoutMs))
            {
                try { p.Kill(entireProcessTree: true); } catch { }
                return null;
            }
            string stdout = string.Empty, stderr = string.Empty;
            try { stdout = stdoutTask.GetAwaiter().GetResult() ?? string.Empty; } catch { }
            try { stderr = stderrTask.GetAwaiter().GetResult() ?? string.Empty; } catch { }
            foreach (var src in new[] { stdout, stderr })
            {
                if (string.IsNullOrWhiteSpace(src)) continue;
                var first = src.Split('\n', StringSplitOptions.RemoveEmptyEntries);
                if (first.Length > 0) return first[0].Trim();
            }
            return null;
        }
        catch
        {
            return null;
        }
    }

    public static bool IsAvailable(string piperExe = "piper") =>
        TryGetVersionLine(piperExe) is not null;
}
