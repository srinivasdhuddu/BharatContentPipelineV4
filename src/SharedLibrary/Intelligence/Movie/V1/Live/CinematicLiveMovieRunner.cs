// Bharat Cinema OS - Phase M7b - CinematicLiveMovieRunner.
//
// LIVE end-to-end orchestrator that drives a real Blender 5.1
// EEVEE-Next render + a real ffmpeg audio-mix + container mux
// to produce a watchable final.mp4 for the locked T7/N1/F1 cell,
// cross-bound to the signed M7a CinematicMovieReceipt.
//
// Namespace contains `.Live.` -> excluded from the vow-11 charter
// by the standard "FullyQualifiedName!~Live" filter.
//
// Env gates:
//   RUN_REAL_RENDER=1   (mandatory)
//   blenderExe          (absolute path, must exist)
//   ffmpegExe           (absolute path, must exist)
//
// HONESTY (vow 8):
//   * The visual leg uses a procedural scene emitted by the
//     `ISceneComposer` registered as `DefaultSceneComposer`.
//     N18 Phase U Wave U.6 extracted the embedded pilot BPY
//     script into `Composition/Stories/T7KrishnaArjunaSceneComposer.cs`
//     so the runner kernel is story-agnostic; tenants register
//     alternate composers at composition root (last-write-wins).
//   * Audio is the real M5 BGM bytes and the real M6 voice
//     verse bytes, produced by the pure Mix() kernels. No audio
//     substitution.
//   * If the gate is off, throws explicitly - NEVER silently
//     downgrades to a placeholder mp4.
//
// Reason-trace Ns = "cinema.movie.t7.live".

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.Movie.V1.Live.Composition;
using SharedLibrary.Intelligence.Movie.V1.Live.Composition.Stories;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Movie.V1.Live;

public static class CinematicLiveMovieRunner
{
    public const string Ns         = "cinema.movie.t7.live";
    public const string GateEnvVar = "RUN_REAL_RENDER";

    public const string FinalOutputFileName = "final.mp4";
    public const string MixedAudioFileName  = "mixed.wav";
    public const string FramesSubdirName    = "frames";
    public const string BpyScriptFileName   = "scene_t7.py";

    // N18 Phase U Wave U.6: swappable scene-composer seam. Bootstrap
    // default is the pilot T7KrishnaArjunaSceneComposer (byte-identical
    // to the pre-U.6 embedded script). Tenants override at composition
    // root: `CinematicLiveMovieRunner.DefaultSceneComposer = new ...`
    // Last-write-wins. Reason-trace Ns: cinema.movie.live.composer.
    public static ISceneComposer DefaultSceneComposer { get; set; } =
        new T7KrishnaArjunaSceneComposer();

    // Visual budget for the live deliverable. 5 fps x 30 s = 150
    // frames at 1920x1080 EEVEE-Next sample=1 fits in a single-box
    // render budget. Higher-fps cinema rerun is deferred debt
    // (D-T7-FULL-FPS), tracked separately.
    public const int LiveFramesPerSecond = 5;
    public const int LiveRenderSamples   = 1;
    public const int VisualWidthPx       = 1920;
    public const int VisualHeightPx      = 1080;

    public static bool IsLiveRenderEnabled() =>
        string.Equals(Environment.GetEnvironmentVariable(GateEnvVar), "1", StringComparison.Ordinal);

    /// <summary>
    /// Drive the end-to-end live render. Caller supplies the signed
    /// M7a CinematicMovieReceipt and the real byte payloads of M5
    /// BGM + M6 voice verses (in beat order). Returns the signed
    /// <see cref="CinematicLiveMovieReceipt"/>.
    /// </summary>
    public static CinematicLiveMovieReceipt Render(
        CinematicMovieReceipt   movie,
        byte[]                  bgmWavBytes,
        IReadOnlyList<byte[]>   voiceWavBytesPerBeat,
        string                  outputDir,
        string                  blenderExeAbsPath,
        string                  ffmpegExeAbsPath,
        TimeSpan                timeout,
        BigInteger              d,
        BigInteger              eExp,
        BigInteger              n)
    {
        ArgumentNullException.ThrowIfNull(movie);
        ArgumentNullException.ThrowIfNull(bgmWavBytes);
        ArgumentNullException.ThrowIfNull(voiceWavBytesPerBeat);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputDir);
        ArgumentException.ThrowIfNullOrWhiteSpace(blenderExeAbsPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(ffmpegExeAbsPath);

        if (!IsLiveRenderEnabled())
            throw new InvalidOperationException(Reason("live-render-gate-off|set RUN_REAL_RENDER=1 to enable"));
        if (string.IsNullOrEmpty(movie.MovieHashBlake2b) || string.IsNullOrEmpty(movie.SignatureHex))
            throw new InvalidOperationException(Reason("movie-receipt-unsigned"));
        if (!File.Exists(blenderExeAbsPath))
            throw new FileNotFoundException(Reason("blender-not-found|" + blenderExeAbsPath), blenderExeAbsPath);
        if (!File.Exists(ffmpegExeAbsPath))
            throw new FileNotFoundException(Reason("ffmpeg-not-found|"  + ffmpegExeAbsPath), ffmpegExeAbsPath);
        if (bgmWavBytes.Length == 0)
            throw new InvalidOperationException(Reason("bgm-wav-bytes-empty"));
        if (voiceWavBytesPerBeat.Count == 0)
            throw new InvalidOperationException(Reason("voice-wav-bytes-empty"));
        if (voiceWavBytesPerBeat.Count != movie.BeatCount)
            throw new InvalidOperationException(Reason(
                $"voice-count-mismatch|expected={movie.BeatCount}|actual={voiceWavBytesPerBeat.Count}"));
        for (int i = 0; i < voiceWavBytesPerBeat.Count; i++)
        {
            var b = voiceWavBytesPerBeat[i];
            if (b is null || b.Length == 0)
                throw new InvalidOperationException(Reason($"voice-wav-bytes-empty|index={i}"));
        }
        if (movie.StoryAxisTag    != CinematicMovieReceipt.LockedStoryAxisTag)
            throw new InvalidOperationException(Reason("story-axis-not-locked"));
        if (movie.NativityAxisTag != CinematicMovieReceipt.LockedNativityAxisTag)
            throw new InvalidOperationException(Reason("nativity-axis-not-locked"));
        if (movie.FormatAxisTag   != CinematicMovieReceipt.LockedFormatAxisTag)
            throw new InvalidOperationException(Reason("format-axis-not-locked"));

        Directory.CreateDirectory(outputDir);
        var framesDir = Path.Combine(outputDir, FramesSubdirName);
        if (Directory.Exists(framesDir))
            Directory.Delete(framesDir, recursive: true);
        Directory.CreateDirectory(framesDir);

        double requiredSeconds = movie.RequiredSeconds;
        int    fps             = LiveFramesPerSecond;
        int    totalFrames     = (int)Math.Round(requiredSeconds * fps);

        // ---- Step 1: emit bpy script + spawn Blender ----
        var bpyPath = Path.Combine(outputDir, BpyScriptFileName);
        File.WriteAllText(bpyPath, DefaultSceneComposer.BuildBpyScript(movie));
        InvokeBlender(blenderExeAbsPath, bpyPath, framesDir,
                      totalFrames, VisualWidthPx, VisualHeightPx,
                      LiveRenderSamples, timeout);

        var framePngs = Directory.GetFiles(framesDir, "frame_*.png")
                                 .OrderBy(p => p, StringComparer.Ordinal)
                                 .ToList();
        if (framePngs.Count != totalFrames)
            throw new InvalidOperationException(Reason(
                $"frame-count-mismatch|expected={totalFrames}|actual={framePngs.Count}"));

        // ---- Step 2: write WAVs + ffmpeg audio mix ----
        var bgmPath = Path.Combine(outputDir, "bgm.wav");
        File.WriteAllBytes(bgmPath, bgmWavBytes);

        var voicePaths = new List<string>(voiceWavBytesPerBeat.Count);
        for (int i = 0; i < voiceWavBytesPerBeat.Count; i++)
        {
            var vp = Path.Combine(outputDir,
                "voice_" + i.ToString("D2", CultureInfo.InvariantCulture) + ".wav");
            File.WriteAllBytes(vp, voiceWavBytesPerBeat[i]);
            voicePaths.Add(vp);
        }

        var mixedPath = Path.Combine(outputDir, MixedAudioFileName);
        InvokeFfmpegAudioMix(ffmpegExeAbsPath, bgmPath, voicePaths,
                             mixedPath, requiredSeconds, timeout);

        var mixedBytes = File.ReadAllBytes(mixedPath);
        if (mixedBytes.Length == 0)
            throw new InvalidOperationException(Reason("mixed-audio-empty"));

        // ---- Step 3: ffmpeg mux frames + mixed audio -> final.mp4 ----
        var finalPath = Path.Combine(outputDir, FinalOutputFileName);
        InvokeFfmpegMux(ffmpegExeAbsPath, framesDir, mixedPath,
                        finalPath, fps, timeout);

        var finalBytes = File.ReadAllBytes(finalPath);
        if (finalBytes.Length == 0)
            throw new InvalidOperationException(Reason("final-mp4-empty"));

        var finalHash = Convert.ToHexString(Blake2bHash.Hash(finalBytes, 32).Digest);
        var mixedHash = Convert.ToHexString(Blake2bHash.Hash(mixedBytes, 32).Digest);

        var unsigned = new CinematicLiveMovieReceipt(
            Schema:                       CinematicLiveMovieReceipt.SchemaTag,
            StoryAxisTag:                 movie.StoryAxisTag,
            NativityAxisTag:              movie.NativityAxisTag,
            FormatAxisTag:                movie.FormatAxisTag,
            ContentMode:                  CinematicLiveMovieReceipt.ContentModeProceduralStandins,
            BlenderEngine:                CinematicLiveMovieReceipt.EngineEeveeNext,
            BlenderRenderSamples:         LiveRenderSamples,
            VisualWidthPx:                VisualWidthPx,
            VisualHeightPx:               VisualHeightPx,
            FrameCount:                   framePngs.Count,
            FramesPerSecond:              fps,
            DurationSeconds:              requiredSeconds,
            AudioSampleRate:              movie.AudioSampleRate,
            AudioChannelCount:            movie.AudioChannelCount,
            AudioBitDepth:                movie.AudioBitDepth,
            SourceMovieHashBlake2b:       movie.MovieHashBlake2b,
            MixedAudioWavBytesHashBlake2b: mixedHash,
            FinalMp4RelPath:              FinalOutputFileName,
            FinalMp4Bytes:                finalBytes.LongLength,
            FinalMp4HashBlake2b:          finalHash,
            LiveMovieHashBlake2b:         "",
            Reason:                       Reason(
                $"rendered|frames={framePngs.Count}|fps={fps}|bytes={finalBytes.LongLength}"),
            SignatureHex:                 "");

        return Sign(unsigned, d, eExp, n);
    }

    // ---------------------------------------------------------------
    // Blender subprocess
    // ---------------------------------------------------------------
    private static void InvokeBlender(
        string blenderExe, string bpyPath, string framesDir,
        int totalFrames, int width, int height, int samples,
        TimeSpan timeout)
    {
        var psi = new ProcessStartInfo
        {
            FileName               = blenderExe,
            UseShellExecute        = false,
            RedirectStandardOutput = true,
            RedirectStandardError  = true,
            CreateNoWindow         = true,
        };
        psi.ArgumentList.Add("-b");
        psi.ArgumentList.Add("--python");
        psi.ArgumentList.Add(bpyPath);
        psi.ArgumentList.Add("--");
        psi.ArgumentList.Add(framesDir);
        psi.ArgumentList.Add(totalFrames.ToString(CultureInfo.InvariantCulture));
        psi.ArgumentList.Add(width.ToString(CultureInfo.InvariantCulture));
        psi.ArgumentList.Add(height.ToString(CultureInfo.InvariantCulture));
        psi.ArgumentList.Add(samples.ToString(CultureInfo.InvariantCulture));

        RunProcess(psi, timeout, "blender");
    }

    // ---------------------------------------------------------------
    // ffmpeg - mix BGM (lowered) + voices (sequentially placed)
    // ---------------------------------------------------------------
    private static void InvokeFfmpegAudioMix(
        string ffmpegExe, string bgmPath, IReadOnlyList<string> voicePaths,
        string outPath, double totalSeconds, TimeSpan timeout)
    {
        var psi = new ProcessStartInfo
        {
            FileName               = ffmpegExe,
            UseShellExecute        = false,
            RedirectStandardOutput = true,
            RedirectStandardError  = true,
            CreateNoWindow         = true,
        };
        psi.ArgumentList.Add("-y");
        psi.ArgumentList.Add("-i"); psi.ArgumentList.Add(bgmPath);
        foreach (var v in voicePaths)
        {
            psi.ArgumentList.Add("-i"); psi.ArgumentList.Add(v);
        }

        // Build filter graph:
        //   [0:a]volume=0.45[bg];
        //   [1:a]adelay=ms0|ms0[v0]; ... [N:a]adelay=msN|msN[vN];
        //   [bg][v0]..[vN]amix=inputs=K:duration=longest:normalize=0[out]
        var fb = new StringBuilder();
        fb.Append("[0:a]volume=0.40[bg]");
        double slot = totalSeconds / voicePaths.Count;
        for (int i = 0; i < voicePaths.Count; i++)
        {
            int delayMs = (int)Math.Round(i * slot * 1000.0);
            fb.Append(';').Append('[').Append(i + 1).Append(":a]")
              .Append("adelay=").Append(delayMs.ToString(CultureInfo.InvariantCulture))
              .Append('|').Append(delayMs.ToString(CultureInfo.InvariantCulture))
              .Append(",volume=1.6")
              .Append("[v").Append(i).Append(']');
        }
        fb.Append(';').Append("[bg]");
        for (int i = 0; i < voicePaths.Count; i++)
            fb.Append("[v").Append(i).Append(']');
        fb.Append("amix=inputs=").Append(voicePaths.Count + 1)
          .Append(":duration=longest:normalize=0[out]");

        psi.ArgumentList.Add("-filter_complex"); psi.ArgumentList.Add(fb.ToString());
        psi.ArgumentList.Add("-map"); psi.ArgumentList.Add("[out]");
        psi.ArgumentList.Add("-ac"); psi.ArgumentList.Add("1");
        psi.ArgumentList.Add("-ar"); psi.ArgumentList.Add("22050");
        psi.ArgumentList.Add("-c:a"); psi.ArgumentList.Add("pcm_s16le");
        psi.ArgumentList.Add("-t");   psi.ArgumentList.Add(
            totalSeconds.ToString("F3", CultureInfo.InvariantCulture));
        psi.ArgumentList.Add(outPath);

        RunProcess(psi, timeout, "ffmpeg-audio-mix");
    }

    // ---------------------------------------------------------------
    // ffmpeg - mux PNG sequence + mixed audio -> H.264 mp4
    // ---------------------------------------------------------------
    private static void InvokeFfmpegMux(
        string ffmpegExe, string framesDir, string mixedAudioPath,
        string outPath, int fps, TimeSpan timeout)
    {
        var psi = new ProcessStartInfo
        {
            FileName               = ffmpegExe,
            UseShellExecute        = false,
            RedirectStandardOutput = true,
            RedirectStandardError  = true,
            CreateNoWindow         = true,
        };
        psi.ArgumentList.Add("-y");
        psi.ArgumentList.Add("-framerate"); psi.ArgumentList.Add(
            fps.ToString(CultureInfo.InvariantCulture));
        psi.ArgumentList.Add("-i"); psi.ArgumentList.Add(
            Path.Combine(framesDir, "frame_%04d.png"));
        psi.ArgumentList.Add("-i"); psi.ArgumentList.Add(mixedAudioPath);
        psi.ArgumentList.Add("-c:v"); psi.ArgumentList.Add("libx264");
        psi.ArgumentList.Add("-pix_fmt"); psi.ArgumentList.Add("yuv420p");
        psi.ArgumentList.Add("-crf"); psi.ArgumentList.Add("23");
        psi.ArgumentList.Add("-preset"); psi.ArgumentList.Add("medium");
        psi.ArgumentList.Add("-c:a"); psi.ArgumentList.Add("aac");
        psi.ArgumentList.Add("-b:a"); psi.ArgumentList.Add("128k");
        psi.ArgumentList.Add("-shortest");
        psi.ArgumentList.Add(outPath);

        RunProcess(psi, timeout, "ffmpeg-mux");
    }

    private static void RunProcess(ProcessStartInfo psi, TimeSpan timeout, string tag)
    {
        var stdOut = new StringBuilder();
        var stdErr = new StringBuilder();
        using var proc = new Process { StartInfo = psi, EnableRaisingEvents = false };
        proc.OutputDataReceived += (_, e) => { if (e.Data != null) stdOut.AppendLine(e.Data); };
        proc.ErrorDataReceived  += (_, e) => { if (e.Data != null) stdErr.AppendLine(e.Data); };
        if (!proc.Start())
            throw new InvalidOperationException(Reason($"{tag}-start-failed"));
        proc.BeginOutputReadLine();
        proc.BeginErrorReadLine();
        if (!proc.WaitForExit((int)timeout.TotalMilliseconds))
        {
            try { proc.Kill(entireProcessTree: true); } catch { /* ignore */ }
            throw new InvalidOperationException(Reason($"{tag}-timeout"));
        }
        if (proc.ExitCode != 0)
        {
            var tail = stdErr.ToString();
            if (tail.Length > 2048) tail = tail[^2048..];
            throw new InvalidOperationException(Reason(
                $"{tag}-exit-non-zero|code={proc.ExitCode}|stderr-tail={tail}"));
        }
    }

    // ---------------------------------------------------------------
    // Reason / canonical-JSON / RSA sign / verify
    // ---------------------------------------------------------------
    private static string Reason(string detail) => $"{Ns}|{detail}";

    private static byte[] CanonicalJson(CinematicLiveMovieReceipt r)
    {
        var stripped = r with { LiveMovieHashBlake2b = "", SignatureHex = "" };
        var opts = new JsonSerializerOptions
        {
            WriteIndented        = false,
            PropertyNamingPolicy = null,
            DictionaryKeyPolicy  = null,
            NumberHandling       = JsonNumberHandling.Strict,
            Converters           = { new JsonStringEnumConverter() },
        };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
            JsonSerializer.Serialize(w, stripped, opts);
        return ms.ToArray();
    }

    public static CinematicLiveMovieReceipt Sign(
        CinematicLiveMovieReceipt r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            LiveMovieHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex         = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(CinematicLiveMovieReceipt r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.LiveMovieHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex))         return false;
        var bytes = CanonicalJson(r);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.LiveMovieHashBlake2b,
                           StringComparison.OrdinalIgnoreCase))
            return false;
        var expected = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber,
                                 CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }
}
