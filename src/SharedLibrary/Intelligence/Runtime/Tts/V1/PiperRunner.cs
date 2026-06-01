// Phase A3 — PiperRunner.
//
// Drives Piper TTS when the host has it on PATH; falls back to a
// deterministic placeholder waveform when absent. Returns a signed
// SpeechClip carrying:
//   - audio bytes hash (PCM stored beside the JSON, not inside it),
//   - frame-aligned int-thousandths envelope ready for LipSync,
//   - honest Status field (Real vs Placeholder).
//
// Piper invocation contract (real path):
//   echo "<text>" | piper --model <modelPath> --output_raw
//   -> writes 16-bit LE mono PCM to stdout at the model's native rate.
// If `modelPath` is null OR Piper is not on PATH, we use the placeholder.
//
// Ns: cinema.rcos.runtime.tts

using System;
using System.Collections.Immutable;
using System.Diagnostics;
using System.IO;
using System.Numerics;
using System.Text;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Runtime.Tts.V1;

public static class PiperRunner
{
    public const string Ns = "cinema.rcos.runtime.tts";
    public const int DefaultSampleRateHz = 22050;
    public const int DefaultFramesPerSecond = 24;
    public const string PiperNotAvailableTag = "piper-not-available";

    public static SpeechClip Synthesise(
        string jobId, string clipId, string text,
        string voiceName, string languageTag,
        string fixedUtcIso,
        BigInteger d, BigInteger eExp, BigInteger n,
        int sampleRateHz = DefaultSampleRateHz,
        int framesPerSecond = DefaultFramesPerSecond,
        string piperExe = "piper",
        string? modelPath = null,
        string? workDir = null,
        int piperTimeoutMs = 60_000)
    {
        if (string.IsNullOrWhiteSpace(jobId))    throw new ArgumentException($"{Ns}:job-id-empty", nameof(jobId));
        if (string.IsNullOrWhiteSpace(clipId))   throw new ArgumentException($"{Ns}:clip-id-empty", nameof(clipId));
        if (string.IsNullOrWhiteSpace(text))     throw new ArgumentException($"{Ns}:text-empty", nameof(text));
        if (string.IsNullOrWhiteSpace(voiceName)) throw new ArgumentException($"{Ns}:voice-empty", nameof(voiceName));
        if (string.IsNullOrWhiteSpace(languageTag)) throw new ArgumentException($"{Ns}:language-empty", nameof(languageTag));
        if (sampleRateHz <= 0)    throw new ArgumentOutOfRangeException(nameof(sampleRateHz));
        if (framesPerSecond <= 0) throw new ArgumentOutOfRangeException(nameof(framesPerSecond));

        var versionLine = PiperProbe.TryGetVersionLine(piperExe);
        bool modelAvailable = !string.IsNullOrWhiteSpace(modelPath) && File.Exists(modelPath);

        byte[] pcm;
        SpeechClipStatus status;
        string recordedVersion;

        if (versionLine is null || !modelAvailable)
        {
            pcm = DeterministicPlaceholderWaveform.Build(text, voiceName, jobId, sampleRateHz);
            status = SpeechClipStatus.PiperNotAvailableDeterministicPlaceholder;
            recordedVersion = versionLine is null
                ? PiperNotAvailableTag
                : $"{versionLine}|model-not-available";
        }
        else
        {
            pcm = RunPiper(piperExe, modelPath!, text, workDir, piperTimeoutMs);
            if (pcm.Length == 0)
            {
                pcm = DeterministicPlaceholderWaveform.Build(text, voiceName, jobId, sampleRateHz);
                status = SpeechClipStatus.PiperNotAvailableDeterministicPlaceholder;
                recordedVersion = $"{versionLine}|piper-emitted-no-audio";
            }
            else
            {
                status = SpeechClipStatus.SynthesisedByRealPiper;
                recordedVersion = versionLine;
            }
        }

        int sampleCount = pcm.Length / 2;
        var envelope = EnvelopeExtractor.Extract(pcm, sampleRateHz, framesPerSecond);
        int frameCount = envelope.Length;

        var audioHash = Convert.ToHexString(Blake2bHash.Hash(pcm, 32).Digest);
        var seedBytes = Encoding.UTF8.GetBytes(
            $"{Ns}:{jobId}|{clipId}|{voiceName}|{languageTag}|{sampleRateHz}|{framesPerSecond}|{text}");
        var seedHash = Convert.ToHexString(Blake2bHash.Hash(seedBytes, 32).Digest);

        var unsigned = new SpeechClip(
            Schema: SpeechClip.SchemaTag,
            JobId: jobId, ClipId: clipId, Text: text,
            VoiceName: voiceName, LanguageTag: languageTag,
            SampleRateHz: sampleRateHz, Channels: 1,
            SampleCount: sampleCount,
            FramesPerSecond: framesPerSecond,
            FrameCount: frameCount,
            EnvelopeThousandths: envelope,
            AudioBytesHashBlake2b: audioHash,
            AudioByteLength: pcm.LongLength,
            PiperVersionLine: recordedVersion,
            Status: status,
            ProducedAtUtcIso: fixedUtcIso,
            SeedHashBlake2b: seedHash,
            ClipHashBlake2b: "", SignatureHex: "");
        var signed = SpeechClipSigner.Sign(unsigned, d, eExp, n);

        // Stash the PCM under the work dir alongside any caller-supplied artefacts.
        if (workDir is not null)
        {
            Directory.CreateDirectory(workDir);
            File.WriteAllBytes(Path.Combine(workDir, $"{clipId}.pcm"), pcm);
        }
        return signed;
    }

    /// <summary>Direct (no-Piper-needed) entry point: returns PCM the runner produced for caller use.</summary>
    public static (SpeechClip Clip, byte[] Pcm) SynthesiseWithPcm(
        string jobId, string clipId, string text,
        string voiceName, string languageTag,
        string fixedUtcIso,
        BigInteger d, BigInteger eExp, BigInteger n,
        int sampleRateHz = DefaultSampleRateHz,
        int framesPerSecond = DefaultFramesPerSecond,
        string piperExe = "piper",
        string? modelPath = null)
    {
        var versionLine = PiperProbe.TryGetVersionLine(piperExe);
        bool modelAvailable = !string.IsNullOrWhiteSpace(modelPath) && File.Exists(modelPath);
        byte[] pcm = (versionLine is null || !modelAvailable)
            ? DeterministicPlaceholderWaveform.Build(text, voiceName, jobId, sampleRateHz)
            : RunPiper(piperExe, modelPath!, text, null, 60_000);
        if (pcm.Length == 0)
            pcm = DeterministicPlaceholderWaveform.Build(text, voiceName, jobId, sampleRateHz);

        var clip = Synthesise(jobId, clipId, text, voiceName, languageTag, fixedUtcIso,
                              d, eExp, n, sampleRateHz, framesPerSecond, piperExe, modelPath);
        return (clip, pcm);
    }

    private static byte[] RunPiper(string exe, string modelPath, string text, string? workDir, int timeoutMs)
    {
        workDir ??= Path.Combine(Path.GetTempPath(), $"bcp-piper-{Guid.NewGuid():N}");
        Directory.CreateDirectory(workDir);
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = exe,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
                WorkingDirectory = workDir,
            };
            psi.ArgumentList.Add("--model");
            psi.ArgumentList.Add(modelPath);
            psi.ArgumentList.Add("--output_raw");

            using var p = Process.Start(psi) ?? throw new InvalidOperationException($"{Ns}|piper-start-null");
            p.StandardInput.Write(text);
            p.StandardInput.Close();

            using var ms = new MemoryStream();
            // Drain stderr async so piper cannot deadlock filling its err pipe.
            var stderrTask = p.StandardError.ReadToEndAsync();
            p.StandardOutput.BaseStream.CopyTo(ms);
            if (!p.WaitForExit(timeoutMs))
            {
                try { p.Kill(entireProcessTree: true); } catch { }
                return Array.Empty<byte>();
            }
            try { _ = stderrTask.GetAwaiter().GetResult(); } catch { }
            return p.ExitCode == 0 ? ms.ToArray() : Array.Empty<byte>();
        }
        catch
        {
            return Array.Empty<byte>();
        }
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
