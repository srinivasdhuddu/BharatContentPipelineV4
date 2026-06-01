// Bharat Cinema OS - Epic I4 - ThirtySecondDemoComposer.
//
// Pure-static. Two surfaces:
//   1. Compose(beats, framesPerSecond, requiredSeconds, d, e, n)
//      - PURE kernel. For each beat the (signed I2 FrameBundleReceipt,
//        signed CTVE-6 CtveDemoAuthorisationReceipt) pair is verified
//        (both signatures + bundle.BeatId == auth.BeatId). BeatIds must
//        be globally distinct. Per-beat merkle leaf =
//          Blake2b-256( bundleHash | authHash | frameCount )
//        Demo BeatMerkleHash = Blake2b-256( leaves joined by '|' ).
//        Total frames summed; totalSeconds = totalFrames / fps;
//        REJECT if totalSeconds < requiredSeconds. Otherwise emit a
//        signed ThirtySecondDemoReceipt.
//   2. Stitch(receipt, frameBundles, outMp4, ffmpegExecutable)
//      - LIVE ffmpeg stitcher. Gated on RUN_REAL_RENDER=1. If gate
//        off, throws `cinema.i4.demo|live-render-gate-off`. NEVER
//        silently substitutes a placeholder mp4 (vow 8). Under
//        charter the gate is off; this path is asserted-throws.
//
// Reason-trace Ns = "cinema.i4.demo".

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.Ctve.V1;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Rpr.V1;

public static class ThirtySecondDemoComposer
{
    public const string Ns = "cinema.i4.demo";
    public const string GateEnvVar = "RUN_REAL_RENDER";

    public readonly record struct Beat(
        FrameBundleReceipt Bundle,
        CtveDemoAuthorisationReceipt Authorisation);

    /// <summary>
    /// Pure kernel. Validates every beat's I2 bundle + CTVE-6
    /// authorisation, computes deterministic merkle, asserts runtime
    /// >= <paramref name="requiredSeconds"/>, signs the receipt.
    /// </summary>
    public static ThirtySecondDemoReceipt Compose(
        IReadOnlyList<Beat> beats,
        BigInteger d,
        BigInteger eExp,
        BigInteger n,
        int framesPerSecond = ThirtySecondDemoReceipt.DefaultFramesPerSecond,
        double requiredSeconds = ThirtySecondDemoReceipt.DefaultRequiredSeconds)
    {
        ArgumentNullException.ThrowIfNull(beats);
        if (beats.Count == 0)
            throw new InvalidOperationException(Reason("beats-empty"));
        if (framesPerSecond < 1 || framesPerSecond > 240)
            throw new InvalidOperationException(Reason($"fps-out-of-range|fps={framesPerSecond}"));
        if (!(requiredSeconds > 0.0))
            throw new InvalidOperationException(Reason($"required-seconds-non-positive|required={requiredSeconds.ToString("F6", CultureInfo.InvariantCulture)}"));

        var seenBeatIds = new HashSet<string>(StringComparer.Ordinal);
        var leafBuilder = new StringBuilder();
        int totalFrames = 0;

        for (int i = 0; i < beats.Count; i++)
        {
            var b = beats[i];
            if (b.Bundle is null)
                throw new InvalidOperationException(Reason($"beat-bundle-null|index={i}"));
            if (b.Authorisation is null)
                throw new InvalidOperationException(Reason($"beat-authorisation-null|index={i}"));

            if (string.IsNullOrEmpty(b.Bundle.BundleHashBlake2b) || string.IsNullOrEmpty(b.Bundle.SignatureHex))
                throw new InvalidOperationException(Reason($"beat-bundle-unsigned|index={i}|beat={b.Bundle.BeatId}"));
            if (string.IsNullOrEmpty(b.Authorisation.AuthorisationHashBlake2b) || string.IsNullOrEmpty(b.Authorisation.SignatureHex))
                throw new InvalidOperationException(Reason($"beat-authorisation-unsigned|index={i}|beat={b.Authorisation.BeatId}"));

            if (!EeveeNextRunner.Verify(b.Bundle, eExp, n))
                throw new InvalidOperationException(Reason($"beat-bundle-signature-invalid|index={i}|beat={b.Bundle.BeatId}"));
            if (!CtveDemoGate.Verify(b.Authorisation, eExp, n))
                throw new InvalidOperationException(Reason($"beat-authorisation-signature-invalid|index={i}|beat={b.Authorisation.BeatId}"));

            if (!string.Equals(b.Bundle.BeatId, b.Authorisation.BeatId, StringComparison.Ordinal))
                throw new InvalidOperationException(Reason($"beat-id-mismatch|index={i}|bundle={b.Bundle.BeatId}|authorisation={b.Authorisation.BeatId}"));

            if (!seenBeatIds.Add(b.Bundle.BeatId))
                throw new InvalidOperationException(Reason($"duplicate-beat-id|index={i}|beat={b.Bundle.BeatId}"));

            if (b.Bundle.FrameCount <= 0)
                throw new InvalidOperationException(Reason($"beat-frame-count-non-positive|index={i}|beat={b.Bundle.BeatId}|frames={b.Bundle.FrameCount}"));

            totalFrames += b.Bundle.FrameCount;

            var leafSrc = $"{b.Bundle.BundleHashBlake2b}|{b.Authorisation.AuthorisationHashBlake2b}|{b.Bundle.FrameCount.ToString(CultureInfo.InvariantCulture)}";
            var leaf = Convert.ToHexString(Blake2bHash.Hash(Encoding.UTF8.GetBytes(leafSrc), 32).Digest);
            if (i > 0) leafBuilder.Append('|');
            leafBuilder.Append(leaf);
        }

        var beatMerkle = Convert.ToHexString(Blake2bHash.Hash(Encoding.UTF8.GetBytes(leafBuilder.ToString()), 32).Digest);
        double durationSeconds = (double)totalFrames / framesPerSecond;
        if (durationSeconds < requiredSeconds)
            throw new InvalidOperationException(Reason(
                $"duration-below-required|frames={totalFrames}|fps={framesPerSecond}|seconds={durationSeconds.ToString("F6", CultureInfo.InvariantCulture)}|required={requiredSeconds.ToString("F6", CultureInfo.InvariantCulture)}"));

        var reason = Reason(
            $"composed|beats={beats.Count.ToString(CultureInfo.InvariantCulture)}|frames={totalFrames.ToString(CultureInfo.InvariantCulture)}|fps={framesPerSecond.ToString(CultureInfo.InvariantCulture)}|seconds={durationSeconds.ToString("F6", CultureInfo.InvariantCulture)}|required={requiredSeconds.ToString("F6", CultureInfo.InvariantCulture)}");

        var draft = new ThirtySecondDemoReceipt(
            Schema: ThirtySecondDemoReceipt.SchemaTag,
            BeatCount: beats.Count,
            FramesPerSecond: framesPerSecond,
            TotalFrames: totalFrames,
            DurationSeconds: durationSeconds,
            RequiredSeconds: requiredSeconds,
            BeatMerkleHashBlake2b: beatMerkle,
            Reason: reason,
            DemoHashBlake2b: "",
            SignatureHex: "");

        return Sign(draft, d, eExp, n);
    }

    public static ThirtySecondDemoReceipt Sign(ThirtySecondDemoReceipt r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            DemoHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(ThirtySecondDemoReceipt r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.DemoHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex)) return false;
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.DemoHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expected = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    /// <summary>True iff the live-render env gate is opened.</summary>
    public static bool IsLiveRenderEnabled() =>
        string.Equals(Environment.GetEnvironmentVariable(GateEnvVar), "1", StringComparison.Ordinal);

    /// <summary>
    /// Live ffmpeg stitcher. Gated on <see cref="GateEnvVar"/>.
    /// NEVER silently substitutes a placeholder mp4 (vow 8); if
    /// the gate is off, throws with namespace.
    /// </summary>
    public static string Stitch(
        ThirtySecondDemoReceipt receipt,
        IReadOnlyList<IReadOnlyList<string>> beatPngPathsPerBeat,
        string outMp4Path,
        string ffmpegExecutable = "ffmpeg")
    {
        ArgumentNullException.ThrowIfNull(receipt);
        ArgumentNullException.ThrowIfNull(beatPngPathsPerBeat);
        ArgumentNullException.ThrowIfNull(outMp4Path);
        if (!IsLiveRenderEnabled())
            throw new InvalidOperationException(Reason("live-render-gate-off|set RUN_REAL_RENDER=1 to enable"));
        if (string.IsNullOrWhiteSpace(ffmpegExecutable))
            throw new InvalidOperationException(Reason("ffmpeg-executable-empty"));
        if (string.IsNullOrEmpty(receipt.DemoHashBlake2b) || string.IsNullOrEmpty(receipt.SignatureHex))
            throw new InvalidOperationException(Reason("receipt-unsigned"));
        if (beatPngPathsPerBeat.Count != receipt.BeatCount)
            throw new InvalidOperationException(Reason($"beat-count-mismatch|expected={receipt.BeatCount}|actual={beatPngPathsPerBeat.Count}"));

        var outDir = Path.GetDirectoryName(outMp4Path);
        if (!string.IsNullOrEmpty(outDir)) Directory.CreateDirectory(outDir);

        // Write a concat list (one png glob per beat) and call ffmpeg.
        var listPath = outMp4Path + ".concat.txt";
        using (var w = new StreamWriter(listPath))
        {
            foreach (var perBeat in beatPngPathsPerBeat)
                foreach (var p in perBeat)
                    w.WriteLine($"file '{p.Replace("'", "'\\''", StringComparison.Ordinal)}'");
        }

        var psi = new ProcessStartInfo
        {
            FileName = ffmpegExecutable,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        psi.ArgumentList.Add("-y");
        psi.ArgumentList.Add("-r");
        psi.ArgumentList.Add(receipt.FramesPerSecond.ToString(CultureInfo.InvariantCulture));
        psi.ArgumentList.Add("-f");
        psi.ArgumentList.Add("concat");
        psi.ArgumentList.Add("-safe");
        psi.ArgumentList.Add("0");
        psi.ArgumentList.Add("-i");
        psi.ArgumentList.Add(listPath);
        psi.ArgumentList.Add("-c:v");
        psi.ArgumentList.Add("libx264");
        psi.ArgumentList.Add("-pix_fmt");
        psi.ArgumentList.Add("yuv420p");
        psi.ArgumentList.Add(outMp4Path);

        using var proc = Process.Start(psi)
            ?? throw new InvalidOperationException(Reason("ffmpeg-start-failed"));
        proc.WaitForExit();
        if (proc.ExitCode != 0)
            throw new InvalidOperationException(Reason($"ffmpeg-exit-non-zero|code={proc.ExitCode}"));
        if (!File.Exists(outMp4Path))
            throw new InvalidOperationException(Reason($"mp4-not-written|path={outMp4Path}"));

        return outMp4Path;
    }

    private static byte[] CanonicalJson(ThirtySecondDemoReceipt r)
    {
        var stripped = r with { DemoHashBlake2b = "", SignatureHex = "" };
        var opts = new JsonSerializerOptions
        {
            WriteIndented = false,
            PropertyNamingPolicy = null,
            DictionaryKeyPolicy = null,
            NumberHandling = JsonNumberHandling.Strict,
            Converters = { new JsonStringEnumConverter() },
        };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
            JsonSerializer.Serialize(w, stripped, opts);
        return ms.ToArray();
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
