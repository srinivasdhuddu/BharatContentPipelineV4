// Bharat Five-Tier Local Cinematic Epic — Muxed audio extractor (V3.1 R04b).
//
// Extracts a per-beat audio segment from the final concatenated mp4 as a
// canonical 22 050 Hz mono 16-bit PCM wav, ready to feed into
// `WavGenderClassifier`. Used by `EditorAgent.PostRenderAudit` rule R04b
// MuxedSegmentGender — the truly-end-to-end content gate.
//
// Why this matters beyond R04 (source-wav classification):
//   R04 reads `voice/{beatId}.wav` directly. R04b reads `{testId}.mp4` and
//   verifies the *actually-muxed* audio at the beat's time slot. Catches
//   sequencing bugs where the orchestrator concats the right wav into the
//   *wrong* slot (a regression class that R03 timestamp checks miss because
//   all files are still fresh).
//
// Path strategy: looks for ffmpeg via the FFMPEG_PATH env var first (matches
// the Bharat dev-machine convention C:\ffmpeg\ffmpeg-8.1-full_build\bin\
// ffmpeg.exe), falls back to "ffmpeg" on PATH. If neither is reachable, the
// extractor returns null and the audit emits a Warning (never a Fail) so
// CI environments without ffmpeg do not break the suite.

using System.Diagnostics;

namespace IntegrationTests.FiveTier;

internal static class MuxedAudioExtractor
{
    /// <summary>
    /// Extract a [<paramref name="startSec"/>, <paramref name="startSec"/>+
    /// <paramref name="durationSec"/>] slice of <paramref name="mp4Path"/>'s
    /// audio track to a canonical 22 050 Hz mono 16-bit PCM wav at
    /// <paramref name="outWavPath"/>. Returns true on success, false if
    /// ffmpeg is not available or the extraction failed.
    /// </summary>
    public static bool TryExtract(
        string mp4Path, double startSec, double durationSec, string outWavPath,
        out string error)
    {
        error = string.Empty;
        var ffmpeg = ResolveFfmpeg();
        if (ffmpeg is null)
        {
            error = "ffmpeg not found (set FFMPEG_PATH or add to PATH)";
            return false;
        }
        if (!File.Exists(mp4Path))
        {
            error = $"input mp4 not found: {mp4Path}";
            return false;
        }
        if (durationSec <= 0)
        {
            error = $"non-positive duration {durationSec:F3}s";
            return false;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(outWavPath)!);

        // -ss before -i is fast (keyframe seek) and accurate enough for our
        // 1 s tolerances; -t bounds the slice; -ac 1 -ar 22050 -sample_fmt
        // s16 hits the WavGenderClassifier's expected canonical shape; -vn
        // drops the video track. -y overwrites without prompting.
        var args =
            $"-hide_banner -loglevel error -y " +
            $"-ss {startSec.ToString(System.Globalization.CultureInfo.InvariantCulture)} " +
            $"-t {durationSec.ToString(System.Globalization.CultureInfo.InvariantCulture)} " +
            $"-i \"{mp4Path}\" " +
            $"-vn -ac 1 -ar 22050 -acodec pcm_s16le -sample_fmt s16 " +
            $"\"{outWavPath}\"";

        try
        {
            var psi = new ProcessStartInfo(ffmpeg, args)
            {
                UseShellExecute = false,
                RedirectStandardError = true,
                RedirectStandardOutput = true,
                CreateNoWindow = true,
            };
            using var p = Process.Start(psi)!;
            var stderr = p.StandardError.ReadToEnd();
            p.WaitForExit();
            if (p.ExitCode != 0)
            {
                error = $"ffmpeg exit {p.ExitCode}: {stderr.Trim()}";
                return false;
            }
            return File.Exists(outWavPath) && new FileInfo(outWavPath).Length > 44;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    /// <summary>Find ffmpeg via <c>FFMPEG_PATH</c> env var or PATH.</summary>
    private static string? ResolveFfmpeg()
    {
        var fromEnv = Environment.GetEnvironmentVariable("FFMPEG_PATH");
        if (!string.IsNullOrWhiteSpace(fromEnv) && File.Exists(fromEnv)) return fromEnv;

        // Common Bharat dev-machine install location.
        const string winDefault = @"C:\ffmpeg\ffmpeg-8.1-full_build\bin\ffmpeg.exe";
        if (OperatingSystem.IsWindows() && File.Exists(winDefault)) return winDefault;

        // Probe PATH.
        var name = OperatingSystem.IsWindows() ? "ffmpeg.exe" : "ffmpeg";
        var pathDirs = (Environment.GetEnvironmentVariable("PATH") ?? "")
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries);
        foreach (var dir in pathDirs)
        {
            var candidate = Path.Combine(dir, name);
            if (File.Exists(candidate)) return candidate;
        }
        return null;
    }
}
