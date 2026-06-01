// Phase A1 — BlenderRunner.
//
// Drives a signed Blender 4.5+ Python script through real `bpy` when
// the host has Blender on PATH; otherwise falls back to a deterministic
// placeholder frame and records the fact honestly. The returned
// RenderedArtifact is signed under the charter RSA fixture and carries
// FrameBytesHashBlake2b proving which pixels (real or fallback) were
// produced.
//
// Reason-trace Ns: cinema.rcos.runtime.bpy

using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Runtime.Bpy.V1;

public static class BlenderRunner
{
    public const string Ns = "cinema.rcos.runtime.bpy";
    public const int DefaultFrameWidth = 1280;
    public const int DefaultFrameHeight = 720;
    public const string BlenderNotAvailableTag = "blender-not-available";

    /// <summary>
    /// Render one frame from the given signed Blender Python script,
    /// or fall back to a deterministic placeholder when Blender is
    /// unavailable. The script bytes are hashed and that hash is
    /// recorded inside the signed RenderedArtifact.
    /// </summary>
    public static RenderedArtifact Render(
        string jobId,
        byte[] scriptBytes,
        string fixedUtcIso,
        BigInteger d, BigInteger eExp, BigInteger n,
        int frameWidth = DefaultFrameWidth,
        int frameHeight = DefaultFrameHeight,
        string blenderExe = "blender",
        string? workDir = null,
        int blenderTimeoutMs = 120_000)
    {
        if (string.IsNullOrWhiteSpace(jobId)) throw new ArgumentException($"{Ns}:job-id-empty", nameof(jobId));
        if (scriptBytes is null || scriptBytes.Length == 0) throw new ArgumentException($"{Ns}:script-empty", nameof(scriptBytes));
        if (string.IsNullOrWhiteSpace(fixedUtcIso)) throw new ArgumentException($"{Ns}:utc-empty", nameof(fixedUtcIso));
        if (frameWidth <= 0 || frameHeight <= 0) throw new ArgumentOutOfRangeException(nameof(frameWidth));

        // 1) Hash the script bytes — this is what the bundle signer will compare against.
        var scriptHashHex = Convert.ToHexString(Blake2bHash.Hash(scriptBytes, 32).Digest);

        // 2) Probe Blender.
        var versionLine = BlenderProbe.TryGetVersionLine(blenderExe);

        byte[] frameBytes;
        RenderedArtifactStatus status;
        string recordedVersion;

        if (versionLine is null)
        {
            // Honest fallback — no inflated verdict.
            frameBytes = DeterministicPlaceholderFrame.Build(scriptHashHex, jobId, frameWidth, frameHeight);
            status = RenderedArtifactStatus.BlenderNotAvailableDeterministicPlaceholder;
            recordedVersion = BlenderNotAvailableTag;
        }
        else
        {
            // 3) Real Blender invocation. Write script to a temp file, point Blender at it.
            //    We intentionally use a fresh temp dir so re-runs cannot collide.
            workDir ??= Path.Combine(Path.GetTempPath(), $"bcp-bpy-{Guid.NewGuid():N}");
            Directory.CreateDirectory(workDir);
            var scriptPath = Path.Combine(workDir, "render.py");
            File.WriteAllBytes(scriptPath, scriptBytes);
            var outputPath = Path.Combine(workDir, "out.png");

            var psi = new ProcessStartInfo
            {
                FileName = blenderExe,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
                WorkingDirectory = workDir,
            };
            psi.ArgumentList.Add("--background");
            psi.ArgumentList.Add("--python");
            psi.ArgumentList.Add(scriptPath);
            // Script-side convention: scripts can read BCP_OUTPUT_FRAME for the
            // PNG sink path. Older view-source scripts ignore it; that is fine
            // because the runner still hashes whatever bytes appear at
            // outputPath, and falls back to the deterministic placeholder if
            // the script wrote nothing.
            psi.Environment["BCP_OUTPUT_FRAME"] = outputPath;
            psi.Environment["BCP_FRAME_WIDTH"] = frameWidth.ToString(CultureInfo.InvariantCulture);
            psi.Environment["BCP_FRAME_HEIGHT"] = frameHeight.ToString(CultureInfo.InvariantCulture);

            bool wroteFrame;
            try
            {
                using var p = Process.Start(psi) ?? throw new InvalidOperationException(Reason("process-start-null"));
                // Drain pipes async so Blender can never deadlock on stdout/stderr.
                var stdoutTask = p.StandardOutput.ReadToEndAsync();
                var stderrTask = p.StandardError.ReadToEndAsync();
                if (!p.WaitForExit(blenderTimeoutMs))
                {
                    try { p.Kill(entireProcessTree: true); } catch { }
                    throw new InvalidOperationException(Reason("blender-timeout"));
                }
                try { _ = stdoutTask.GetAwaiter().GetResult(); } catch { }
                try { _ = stderrTask.GetAwaiter().GetResult(); } catch { }
                wroteFrame = File.Exists(outputPath) && new FileInfo(outputPath).Length > 0;
            }
            catch (Exception ex) when (ex is not InvalidOperationException)
            {
                throw new InvalidOperationException(Reason($"blender-run-failed:{ex.GetType().Name}"), ex);
            }

            if (wroteFrame)
            {
                frameBytes = File.ReadAllBytes(outputPath);
                status = RenderedArtifactStatus.RenderedByBlender45;
                recordedVersion = versionLine;
            }
            else
            {
                // Blender ran but the script was view-source-only (no PNG written).
                // Stay honest: record fallback status, but keep the real version line
                // so reviewers see "Blender was present, script did not yet emit a frame".
                frameBytes = DeterministicPlaceholderFrame.Build(scriptHashHex, jobId, frameWidth, frameHeight);
                status = RenderedArtifactStatus.BlenderNotAvailableDeterministicPlaceholder;
                recordedVersion = $"{versionLine}|script-emitted-no-frame";
            }
        }

        // 4) Hash the frame bytes and assemble the artefact.
        var frameHashHex = Convert.ToHexString(Blake2bHash.Hash(frameBytes, 32).Digest);
        var unsigned = new RenderedArtifact(
            Schema: RenderedArtifact.SchemaTag,
            JobId: jobId,
            ScriptHashBlake2b: scriptHashHex,
            FrameBytesHashBlake2b: frameHashHex,
            FrameWidth: frameWidth,
            FrameHeight: frameHeight,
            FrameByteLength: frameBytes.LongLength,
            BlenderVersionLine: recordedVersion,
            Status: status,
            ProducedAtUtcIso: fixedUtcIso,
            ArtifactHashBlake2b: "",
            SignatureHex: "");

        return RenderedArtifactSigner.Sign(unsigned, d, eExp, n);
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";

    /// <summary>
    /// Convenience for callers that already hold the script bytes as a string.
    /// </summary>
    public static RenderedArtifact RenderFromString(
        string jobId, string scriptText, string fixedUtcIso,
        BigInteger d, BigInteger eExp, BigInteger n)
        => Render(jobId, Encoding.UTF8.GetBytes(scriptText ?? ""), fixedUtcIso, d, eExp, n);
}
