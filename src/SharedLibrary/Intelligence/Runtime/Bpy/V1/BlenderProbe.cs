// Phase A1 — Probe `blender --version` on PATH.
//
// Pure stateless. Returns either:
//   - the first non-empty stdout line (e.g. "Blender 4.5.0"), OR
//   - null if the executable is absent / errored.
//
// No exceptions escape: a missing Blender is an honest signal, not a fault.

using System;
using System.Diagnostics;

namespace SharedLibrary.Intelligence.Runtime.Bpy.V1;

public static class BlenderProbe
{
    public const string Ns = "cinema.rcos.runtime.bpy.probe";

    /// <summary>
    /// Returns the first stdout line of `blender --version`, or null if
    /// Blender is not installed / errored. Never throws.
    /// </summary>
    public static string? TryGetVersionLine(string blenderExe = "blender", int timeoutMs = 5000)
    {
        if (string.IsNullOrWhiteSpace(blenderExe)) return null;
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = blenderExe,
                Arguments = "--version",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            using var p = Process.Start(psi);
            if (p is null) return null;
            // Drain stdout/stderr asynchronously BEFORE WaitForExit so the
            // child cannot deadlock filling its pipe buffer (~4 KiB on Win).
            var stdoutTask = p.StandardOutput.ReadToEndAsync();
            var stderrTask = p.StandardError.ReadToEndAsync();
            if (!p.WaitForExit(timeoutMs))
            {
                try { p.Kill(entireProcessTree: true); } catch { /* honest swallow */ }
                return null;
            }
            if (p.ExitCode != 0) return null;
            string text;
            try { text = stdoutTask.GetAwaiter().GetResult() ?? string.Empty; } catch { text = string.Empty; }
            try { _ = stderrTask.GetAwaiter().GetResult(); } catch { }
            var lines = text.Split('\n', StringSplitOptions.RemoveEmptyEntries);
            if (lines.Length == 0) return null;
            return lines[0].Trim();
        }
        catch
        {
            // ENOENT, PathTooLong, access denied — all collapse to "not available".
            return null;
        }
    }

    /// <summary>Convenience: true iff TryGetVersionLine returned a value.</summary>
    public static bool IsAvailable(string blenderExe = "blender") =>
        TryGetVersionLine(blenderExe) is not null;
}
