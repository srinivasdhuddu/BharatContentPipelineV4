// Bharat Cinema OS - Phase M5 - EspMixedBgmRenderer.
//
// Sibling primitive to EspBgmSynthesiser. Mirrors the M3/M4
// additive pattern: leaves the existing 4-stem primitive
// byte-stable while adding the single-mono-master surface that
// the M7 ffmpeg mux step actually consumes.
//
// Two surfaces:
//
//   1. Mix(esp, motifLib, durationSeconds, sampleRate) PURE kernel.
//      Returns (unsigned MixedBgmReceipt, riffWavBytes). No I/O,
//      no engine, fully deterministic. Charter-suite testable.
//
//   2. Render(esp, motifLib, durationSeconds, outDir, sampleRate)
//      LIVE writer gated on RUN_REAL_RENDER=1. Writes a single
//      bgm.wav (1-channel, signed 16-bit LE, 22050 Hz by default)
//      under outDir suitable for ffmpeg muxing. NEVER silently
//      substitutes a stub for the gated path (vow 8).
//
// Mix algorithm:
//   - Re-uses EspBgmSynthesiser.SynthesiseStems for the 4 stems.
//   - For each sample i: decode int16 LE from each of the 4
//     stems, sum as long, divide by 4 (each in [-32767, 32767]
//     so sum/4 fits int16 cleanly with no clipping), encode back
//     as int16 LE.
//   - Wrap the mixed PCM in a RIFF/PCM WAV header (mono, 16-bit,
//     sampleRate).
//
// Reason-trace Ns = "cinema.esp.mixed-bgm".

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Esp.V1;

public static class EspMixedBgmRenderer
{
    public const string Ns = "cinema.esp.mixed-bgm";
    public const string GateEnvVar = "RUN_REAL_RENDER";

    public const string DefaultMixedFileName = "bgm.wav";

    /// <summary>
    /// Pure kernel. Returns an unsigned <see cref="MixedBgmReceipt"/>
    /// alongside the full RIFF/PCM .wav byte payload. Caller signs
    /// via <see cref="Sign"/> before persisting / cross-binding.
    /// </summary>
    public static (MixedBgmReceipt Receipt, byte[] WavBytes) Mix(
        EspBgmReceipt esp,
        MotifLibraryReceipt motifLibrary,
        double durationSeconds,
        int sampleRate = MixedBgmReceipt.CinemaSampleRate)
    {
        ArgumentNullException.ThrowIfNull(esp);
        ArgumentNullException.ThrowIfNull(motifLibrary);

        if (string.IsNullOrEmpty(esp.BgmHashBlake2b) || string.IsNullOrEmpty(esp.SignatureHex))
            throw new InvalidOperationException(Reason("esp-unsigned"));
        if (string.IsNullOrEmpty(motifLibrary.MotifLibraryHashBlake2b) || string.IsNullOrEmpty(motifLibrary.SignatureHex))
            throw new InvalidOperationException(Reason("motif-library-unsigned"));
        if (!(durationSeconds >= MixedBgmReceipt.MinSeconds && durationSeconds <= MixedBgmReceipt.MaxSeconds))
            throw new InvalidOperationException(Reason(
                $"duration-out-of-range|seconds={durationSeconds.ToString("F3", CultureInfo.InvariantCulture)}"));
        if (sampleRate != MixedBgmReceipt.CinemaSampleRate)
            throw new InvalidOperationException(Reason(
                $"sample-rate-not-cinema|rate={sampleRate.ToString(CultureInfo.InvariantCulture)}|required={MixedBgmReceipt.CinemaSampleRate}"));

        // Drive the existing 4-stem surface so the StemMerkle binds
        // exactly the bytes the upstream WavBundleReceipt would carry.
        var stemBundle = EspBgmSynthesiser.Bundle(esp, motifLibrary, durationSeconds, sampleRate);
        var stems = EspBgmSynthesiser.SynthesiseStems(esp, motifLibrary, durationSeconds, sampleRate);

        if (stems.Count != WavBundleReceipt.FixedStemCount)
            throw new InvalidOperationException(Reason(
                $"unexpected-stem-count|count={stems.Count}|required={WavBundleReceipt.FixedStemCount}"));

        int sampleCount = stemBundle.SamplesPerStem;
        int byteLen = sampleCount * 2;
        for (int s = 0; s < stems.Count; s++)
        {
            if (stems[s] == null || stems[s].Length != byteLen)
                throw new InvalidOperationException(Reason(
                    $"stem-length-mismatch|stem={s}|expected={byteLen}|actual={(stems[s] == null ? -1 : stems[s].Length)}"));
        }

        var mixed = new byte[byteLen];
        for (int i = 0; i < sampleCount; i++)
        {
            int offset = i * 2;
            long sum = 0;
            for (int s = 0; s < stems.Count; s++)
            {
                short v = (short)(stems[s][offset] | (stems[s][offset + 1] << 8));
                sum += v;
            }
            short mixedSample = (short)(sum / stems.Count);
            mixed[offset] = (byte)(mixedSample & 0xFF);
            mixed[offset + 1] = (byte)((mixedSample >> 8) & 0xFF);
        }

        string mixedPcmHashHex = Convert.ToHexString(Blake2bHash.Hash(mixed, 32).Digest);
        byte[] wavBytes = WrapRiffPcm16Mono(mixed, sampleRate);
        string wavBytesHashHex = Convert.ToHexString(Blake2bHash.Hash(wavBytes, 32).Digest);

        var receipt = new MixedBgmReceipt(
            Schema: MixedBgmReceipt.SchemaTag,
            BeatId: esp.BeatId,
            StoryAxisTag: esp.StoryAxisTag,
            NativityAxisTag: esp.NativityAxisTag,
            DurationSeconds: durationSeconds,
            SampleRate: sampleRate,
            ChannelCount: MixedBgmReceipt.RequiredChannelCount,
            BitDepth: MixedBgmReceipt.RequiredBitDepth,
            SampleCount: sampleCount,
            SourceBgmHashBlake2b: esp.BgmHashBlake2b,
            SourceMotifLibraryHashBlake2b: motifLibrary.MotifLibraryHashBlake2b,
            StemMerklePcmHashBlake2b: stemBundle.PcmBytesMerkleHashBlake2b,
            MixedPcmHashBlake2b: mixedPcmHashHex,
            MixedWavBytesHashBlake2b: wavBytesHashHex,
            MixedBgmHashBlake2b: "",
            Reason: Reason($"mixed|samples={sampleCount}|sr={sampleRate}|seconds={durationSeconds.ToString("F3", CultureInfo.InvariantCulture)}"),
            SignatureHex: "");

        return (receipt, wavBytes);
    }

    /// <summary>
    /// Live writer gated on <see cref="GateEnvVar"/>. Writes a
    /// single bgm.wav (1-channel, signed 16-bit LE PCM) into
    /// <paramref name="outDir"/>. Throws "live-render-gate-off"
    /// when RUN_REAL_RENDER is not set to "1" - never silently
    /// substitutes a stub.
    /// </summary>
    public static MixedBgmReceipt Render(
        EspBgmReceipt esp,
        MotifLibraryReceipt motifLibrary,
        double durationSeconds,
        string outDir,
        int sampleRate = MixedBgmReceipt.CinemaSampleRate)
    {
        ArgumentNullException.ThrowIfNull(outDir);
        if (!IsLiveRenderEnabled())
            throw new InvalidOperationException(Reason("live-render-gate-off|set RUN_REAL_RENDER=1 to enable"));

        var (receipt, wavBytes) = Mix(esp, motifLibrary, durationSeconds, sampleRate);
        Directory.CreateDirectory(outDir);
        File.WriteAllBytes(Path.Combine(outDir, DefaultMixedFileName), wavBytes);
        return receipt;
    }

    public static bool IsLiveRenderEnabled() =>
        string.Equals(Environment.GetEnvironmentVariable(GateEnvVar), "1", StringComparison.Ordinal);

    private static byte[] WrapRiffPcm16Mono(byte[] pcm, int sampleRate)
    {
        const int channels = 1;
        const int bitDepth = 16;
        int byteRate = sampleRate * channels * (bitDepth / 8);
        short blockAlign = (short)(channels * (bitDepth / 8));

        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms, Encoding.ASCII);
        w.Write(Encoding.ASCII.GetBytes("RIFF"));
        w.Write(36 + pcm.Length);
        w.Write(Encoding.ASCII.GetBytes("WAVE"));
        w.Write(Encoding.ASCII.GetBytes("fmt "));
        w.Write(16);
        w.Write((short)1); // PCM
        w.Write((short)channels);
        w.Write(sampleRate);
        w.Write(byteRate);
        w.Write(blockAlign);
        w.Write((short)bitDepth);
        w.Write(Encoding.ASCII.GetBytes("data"));
        w.Write(pcm.Length);
        w.Write(pcm);
        return ms.ToArray();
    }

    private static byte[] CanonicalJson(MixedBgmReceipt r)
    {
        var stripped = r with { MixedBgmHashBlake2b = "", SignatureHex = "" };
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

    public static MixedBgmReceipt Sign(MixedBgmReceipt r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            MixedBgmHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(MixedBgmReceipt r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.MixedBgmHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex)) return false;
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.MixedBgmHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expected = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
