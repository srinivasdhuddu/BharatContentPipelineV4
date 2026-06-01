// Phase A4 — FfmpegMuxer.
//
// Muxes a frame sequence (PNG bytes) + 16-bit LE mono PCM into an MP4
// container under ffmpeg when present on PATH; otherwise emits a
// byte-deterministic tagged placeholder so the pipeline still produces
// a signed VideoArtifact. The signed record carries:
//   - per-frame Blake2b hashes (proving exactly which pixels went in),
//   - audio bytes hash,
//   - container bytes hash + length,
//   - honest Status field.
//
// ffmpeg invocation (real path):
//   ffmpeg -y -framerate <fps> -i frame_%06d.png
//          -f s16le -ar <rate> -ac 1 -i audio.pcm
//          -c:v libx264 -pix_fmt yuv420p -preset veryfast
//          -c:a aac -shortest out.mp4
//
// Ns: cinema.rcos.runtime.mux

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Runtime.Mux.V1;

public static class FfmpegMuxer
{
    public const string Ns = "cinema.rcos.runtime.mux";
    public const string FfmpegNotAvailableTag = "ffmpeg-not-available";

    public static VideoArtifact Mux(
        string jobId, string clipId,
        IReadOnlyList<byte[]> framePngBytes,
        byte[] pcm16LeMono,
        int framesPerSecond, int frameWidth, int frameHeight,
        int sampleRateHz,
        string fixedUtcIso,
        BigInteger d, BigInteger eExp, BigInteger n,
        string ffmpegExe = "ffmpeg",
        string? workDir = null,
        int ffmpegTimeoutMs = 120_000)
    {
        if (string.IsNullOrWhiteSpace(jobId))  throw new ArgumentException($"{Ns}:job-id-empty", nameof(jobId));
        if (string.IsNullOrWhiteSpace(clipId)) throw new ArgumentException($"{Ns}:clip-id-empty", nameof(clipId));
        if (framePngBytes is null || framePngBytes.Count == 0)
            throw new ArgumentException($"{Ns}:frames-empty", nameof(framePngBytes));
        if (pcm16LeMono is null) throw new ArgumentNullException(nameof(pcm16LeMono));
        if (pcm16LeMono.Length % 2 != 0) throw new ArgumentException($"{Ns}:pcm-bytes-not-even", nameof(pcm16LeMono));
        if (framesPerSecond <= 0)        throw new ArgumentOutOfRangeException(nameof(framesPerSecond));
        if (frameWidth <= 0 || frameHeight <= 0) throw new ArgumentOutOfRangeException(nameof(frameWidth));
        if (sampleRateHz <= 0)           throw new ArgumentOutOfRangeException(nameof(sampleRateHz));
        if (string.IsNullOrWhiteSpace(fixedUtcIso)) throw new ArgumentException($"{Ns}:utc-empty", nameof(fixedUtcIso));

        int frameCount = framePngBytes.Count;
        int sampleCount = pcm16LeMono.Length / 2;

        // 1) Hash every frame (in order) and the PCM — these go inside the signature.
        var frameHashes = ImmutableArray.CreateBuilder<string>(frameCount);
        for (int i = 0; i < frameCount; i++)
        {
            if (framePngBytes[i] is null || framePngBytes[i].Length == 0)
                throw new ArgumentException($"{Ns}:frame-empty-at:{i}", nameof(framePngBytes));
            frameHashes.Add(Convert.ToHexString(Blake2bHash.Hash(framePngBytes[i], 32).Digest));
        }
        var audioHash = Convert.ToHexString(Blake2bHash.Hash(pcm16LeMono, 32).Digest);

        // 2) Probe ffmpeg.
        var versionLine = FfmpegProbe.TryGetVersionLine(ffmpegExe);

        byte[] containerBytes;
        VideoArtifactStatus status;
        string recordedVersion;

        if (versionLine is null)
        {
            containerBytes = DeterministicPlaceholderContainer.Build(
                jobId, clipId, fixedUtcIso, framesPerSecond, frameWidth, frameHeight,
                frameCount, sampleRateHz, sampleCount, audioHash, frameHashes);
            status = VideoArtifactStatus.FfmpegNotAvailableDeterministicPlaceholder;
            recordedVersion = FfmpegNotAvailableTag;
        }
        else
        {
            containerBytes = RunFfmpeg(
                ffmpegExe, framePngBytes, pcm16LeMono,
                framesPerSecond, sampleRateHz, workDir, ffmpegTimeoutMs);
            if (containerBytes.Length == 0)
            {
                containerBytes = DeterministicPlaceholderContainer.Build(
                    jobId, clipId, fixedUtcIso, framesPerSecond, frameWidth, frameHeight,
                    frameCount, sampleRateHz, sampleCount, audioHash, frameHashes);
                status = VideoArtifactStatus.FfmpegNotAvailableDeterministicPlaceholder;
                recordedVersion = $"{versionLine}|ffmpeg-emitted-no-output";
            }
            else
            {
                status = VideoArtifactStatus.MuxedByRealFfmpeg;
                recordedVersion = versionLine;
            }
        }

        var containerHash = Convert.ToHexString(Blake2bHash.Hash(containerBytes, 32).Digest);
        var seedBytes = Encoding.UTF8.GetBytes(
            $"{Ns}:{jobId}|{clipId}|{framesPerSecond}|{frameWidth}x{frameHeight}|{sampleRateHz}|{frameCount}|{sampleCount}");
        var seedHash = Convert.ToHexString(Blake2bHash.Hash(seedBytes, 32).Digest);

        var unsigned = new VideoArtifact(
            Schema: VideoArtifact.SchemaTag,
            JobId: jobId, ClipId: clipId,
            FrameCount: frameCount,
            FramesPerSecond: framesPerSecond,
            FrameWidth: frameWidth, FrameHeight: frameHeight,
            SampleRateHz: sampleRateHz, Channels: 1,
            SampleCount: sampleCount,
            FrameHashesBlake2b: frameHashes.MoveToImmutable(),
            AudioBytesHashBlake2b: audioHash,
            AudioByteLength: pcm16LeMono.LongLength,
            ContainerBytesHashBlake2b: containerHash,
            ContainerByteLength: containerBytes.LongLength,
            FfmpegVersionLine: recordedVersion,
            Status: status,
            ProducedAtUtcIso: fixedUtcIso,
            SeedHashBlake2b: seedHash,
            ArtifactHashBlake2b: "", SignatureHex: "");
        var signed = VideoArtifactSigner.Sign(unsigned, d, eExp, n);

        if (workDir is not null)
        {
            Directory.CreateDirectory(workDir);
            File.WriteAllBytes(Path.Combine(workDir, $"{clipId}.mp4"), containerBytes);
        }
        return signed;
    }

    public static (VideoArtifact Artifact, byte[] Container) MuxWithBytes(
        string jobId, string clipId,
        IReadOnlyList<byte[]> framePngBytes,
        byte[] pcm16LeMono,
        int framesPerSecond, int frameWidth, int frameHeight,
        int sampleRateHz, string fixedUtcIso,
        BigInteger d, BigInteger eExp, BigInteger n,
        string ffmpegExe = "ffmpeg")
    {
        // Replay the mux without writing to disk just to return the bytes alongside the artifact.
        var versionLine = FfmpegProbe.TryGetVersionLine(ffmpegExe);
        byte[] container;
        if (versionLine is null)
        {
            var fh = new List<string>(framePngBytes.Count);
            foreach (var f in framePngBytes)
                fh.Add(Convert.ToHexString(Blake2bHash.Hash(f, 32).Digest));
            var audioHash = Convert.ToHexString(Blake2bHash.Hash(pcm16LeMono, 32).Digest);
            container = DeterministicPlaceholderContainer.Build(
                jobId, clipId, fixedUtcIso, framesPerSecond, frameWidth, frameHeight,
                framePngBytes.Count, sampleRateHz, pcm16LeMono.Length / 2, audioHash, fh);
        }
        else
        {
            container = RunFfmpeg(ffmpegExe, framePngBytes, pcm16LeMono, framesPerSecond, sampleRateHz, null, 120_000);
        }
        var artifact = Mux(jobId, clipId, framePngBytes, pcm16LeMono,
            framesPerSecond, frameWidth, frameHeight, sampleRateHz, fixedUtcIso,
            d, eExp, n, ffmpegExe);
        return (artifact, container);
    }

    private static byte[] RunFfmpeg(
        string exe, IReadOnlyList<byte[]> framePngBytes, byte[] pcm,
        int fps, int sampleRateHz, string? workDir, int timeoutMs)
    {
        workDir ??= Path.Combine(Path.GetTempPath(), $"bcp-ffmpeg-{Guid.NewGuid():N}");
        Directory.CreateDirectory(workDir);
        try
        {
            for (int i = 0; i < framePngBytes.Count; i++)
                File.WriteAllBytes(
                    Path.Combine(workDir, $"frame_{i.ToString("D6", CultureInfo.InvariantCulture)}.png"),
                    framePngBytes[i]);
            var pcmPath = Path.Combine(workDir, "audio.pcm");
            File.WriteAllBytes(pcmPath, pcm);
            var outPath = Path.Combine(workDir, "out.mp4");

            var psi = new ProcessStartInfo
            {
                FileName = exe,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
                WorkingDirectory = workDir,
            };
            foreach (var a in new[]
            {
                "-y",
                "-framerate", fps.ToString(CultureInfo.InvariantCulture),
                "-i", "frame_%06d.png",
                "-f", "s16le",
                "-ar", sampleRateHz.ToString(CultureInfo.InvariantCulture),
                "-ac", "1",
                "-i", "audio.pcm",
                "-c:v", "libx264",
                "-pix_fmt", "yuv420p",
                "-preset", "veryfast",
                "-c:a", "aac",
                "-shortest",
                "out.mp4",
            })
            {
                psi.ArgumentList.Add(a);
            }
            using var p = Process.Start(psi);
            if (p is null) return Array.Empty<byte>();
            // Drain stdout/stderr asynchronously so ffmpeg cannot deadlock
            // filling its pipe buffers (it logs many lines to stderr during
            // encode).
            var stdoutTask = p.StandardOutput.ReadToEndAsync();
            var stderrTask = p.StandardError.ReadToEndAsync();
            if (!p.WaitForExit(timeoutMs))
            {
                try { p.Kill(entireProcessTree: true); } catch { }
                return Array.Empty<byte>();
            }
            try { _ = stdoutTask.GetAwaiter().GetResult(); } catch { }
            try { _ = stderrTask.GetAwaiter().GetResult(); } catch { }
            if (p.ExitCode != 0 || !File.Exists(outPath)) return Array.Empty<byte>();
            var info = new FileInfo(outPath);
            return info.Length == 0 ? Array.Empty<byte>() : File.ReadAllBytes(outPath);
        }
        catch
        {
            return Array.Empty<byte>();
        }
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
