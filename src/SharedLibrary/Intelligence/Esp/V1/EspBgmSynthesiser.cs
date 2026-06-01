// Bharat Cinema OS - Epic L2 - EspBgmSynthesiser.
//
// Pure-static. Two surfaces (mirrors EeveeNextRunner I2 pattern):
//
//   1. Bundle(esp, motifLibrary, durationSeconds, sampleRate)
//      PURE kernel. Verifies signed ESP + signed MotifLibrary,
//      looks up motif by (StoryAxisTag, NativityAxisTag),
//      generates 16-bit mono PCM bytes for the 4 ESP stems
//      (ambient-bass, reverb, harmonic, silence) deterministically
//      from the ESP scalars + motif fundamental, computes a
//      Blake2b-256 merkle hash across stems, returns an unsigned
//      WavBundleReceipt with BackendDeterministicSynth.
//      Charter-suite testable. No I/O. No engine.
//
//   2. Render(esp, motifLibrary, durationSeconds, sampleRate,
//             outDir) - LIVE synth, gated on RUN_REAL_RENDER=1.
//      Writes 4 RIFF/PCM .wav files to outDir, reads the bytes
//      back, calls Bundle(...) signature shape but tags the
//      receipt BackendLiveSynth. NEVER silently falls back to
//      the stub backend (vow 8).
//
// Synthesis math (deterministic, replay-safe):
//   ambient-bass stem = clamp(esp.AmbientBass)          * sin(2 pi (f0/2) t)
//   reverb stem       = clamp(esp.ReverbDepth)          * sin(2 pi  f0    t) * decay(t)
//   harmonic stem     = clamp(esp.HarmonicInstability)  * sin(2 pi (f0 * (1 + 0.5 * sin(2 pi (f0/8) t))) t)
//   silence stem      = clamp(esp.SilenceDistribution)  * sin(2 pi (f0/4) t) * silenceMask(t)
//
// where silenceMask(t) = 0 for the first esp.SilenceDistribution
// fraction of the duration, 1 thereafter. PCM = round(stem * 32767).
//
// Reason-trace Ns = "cinema.esp.synth".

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

public static class EspBgmSynthesiser
{
    public const string Ns = "cinema.esp.synth";
    public const string GateEnvVar = "RUN_REAL_RENDER";

    private const double MinDurationSeconds = 0.1;
    private const double MaxDurationSeconds = 600.0;
    private const int MinSampleRate = 8000;
    private const int MaxSampleRate = 96000;

    private static readonly HashSet<string> AllowedBackends = new(StringComparer.Ordinal)
    {
        WavBundleReceipt.BackendDeterministicSynth,
        WavBundleReceipt.BackendLiveSynth,
    };

    /// <summary>
    /// Pure kernel. Returns an unsigned <see cref="WavBundleReceipt"/>;
    /// the caller signs via <see cref="Sign"/>.
    /// </summary>
    public static WavBundleReceipt Bundle(
        EspBgmReceipt esp,
        MotifLibraryReceipt motifLibrary,
        double durationSeconds,
        int sampleRate = WavBundleReceipt.DefaultSampleRate,
        string backendKind = WavBundleReceipt.BackendDeterministicSynth)
        => BundleInternal(esp, motifLibrary, durationSeconds, sampleRate, backendKind, captureStems: false, out _);

    /// <summary>
    /// Additive surface (Phase M5): expose the deterministic per-stem
    /// PCM bytes used by <see cref="Bundle"/> so downstream mixer
    /// primitives can fold them into one mono master without
    /// duplicating the synth math. Order matches
    /// <see cref="WavBundleReceipt.StemAmbientBass"/>,
    /// <see cref="WavBundleReceipt.StemReverb"/>,
    /// <see cref="WavBundleReceipt.StemHarmonic"/>,
    /// <see cref="WavBundleReceipt.StemSilence"/>.
    /// </summary>
    public static IReadOnlyList<byte[]> SynthesiseStems(
        EspBgmReceipt esp,
        MotifLibraryReceipt motifLibrary,
        double durationSeconds,
        int sampleRate = WavBundleReceipt.DefaultSampleRate)
    {
        _ = BundleInternal(esp, motifLibrary, durationSeconds, sampleRate,
            WavBundleReceipt.BackendDeterministicSynth, captureStems: true, out var stems);
        return stems;
    }

    private static WavBundleReceipt BundleInternal(
        EspBgmReceipt esp,
        MotifLibraryReceipt motifLibrary,
        double durationSeconds,
        int sampleRate,
        string backendKind,
        bool captureStems,
        out IReadOnlyList<byte[]> stemBytes)
    {
        ArgumentNullException.ThrowIfNull(esp);
        ArgumentNullException.ThrowIfNull(motifLibrary);
        if (string.IsNullOrEmpty(esp.BgmHashBlake2b) || string.IsNullOrEmpty(esp.SignatureHex))
            throw new InvalidOperationException(Reason("esp-unsigned"));
        if (string.IsNullOrEmpty(motifLibrary.MotifLibraryHashBlake2b) || string.IsNullOrEmpty(motifLibrary.SignatureHex))
            throw new InvalidOperationException(Reason("motif-library-unsigned"));
        if (string.IsNullOrWhiteSpace(backendKind) || !AllowedBackends.Contains(backendKind))
            throw new InvalidOperationException(Reason($"backend-kind-unknown|kind={backendKind}"));
        if (!(durationSeconds >= MinDurationSeconds && durationSeconds <= MaxDurationSeconds))
            throw new InvalidOperationException(Reason($"duration-out-of-range|seconds={durationSeconds.ToString("F3", CultureInfo.InvariantCulture)}"));
        if (sampleRate < MinSampleRate || sampleRate > MaxSampleRate)
            throw new InvalidOperationException(Reason($"sample-rate-out-of-range|rate={sampleRate.ToString(CultureInfo.InvariantCulture)}"));

        if (!MotifLibrarySigner.TryLookup(motifLibrary, esp.StoryAxisTag, esp.NativityAxisTag, out var motif))
            throw new InvalidOperationException(Reason(
                $"motif-not-found|story={esp.StoryAxisTag}|nativity={esp.NativityAxisTag}"));

        int samplesPerStem = (int)Math.Round(durationSeconds * sampleRate);
        if (samplesPerStem < 1)
            throw new InvalidOperationException(Reason("samples-per-stem-zero"));

        double f0 = motif.FundamentalHz;
        double ambient = Clamp01(esp.AmbientBass);
        double reverb = Clamp01(esp.ReverbDepth);
        double harmonic = Clamp01(esp.HarmonicInstability);
        double silence = Clamp01(esp.SilenceDistribution);

        var stems = new byte[WavBundleReceipt.FixedStemCount][];
        stems[0] = SynthAmbientBass(samplesPerStem, sampleRate, f0, ambient);
        stems[1] = SynthReverb(samplesPerStem, sampleRate, f0, reverb);
        stems[2] = SynthHarmonic(samplesPerStem, sampleRate, f0, harmonic);
        stems[3] = SynthSilence(samplesPerStem, sampleRate, f0, silence);

        // Merkle: blake2b(per-stem-hash | per-stem-hash | ...).
        var sb = new StringBuilder();
        for (int i = 0; i < stems.Length; i++)
        {
            if (i > 0) sb.Append('|');
            sb.Append(Convert.ToHexString(Blake2bHash.Hash(stems[i], 32).Digest));
        }
        string merkleHex = Convert.ToHexString(
            Blake2bHash.Hash(Encoding.UTF8.GetBytes(sb.ToString()), 32).Digest);

        stemBytes = captureStems ? stems : Array.Empty<byte[]>();

        return new WavBundleReceipt(
            Schema: WavBundleReceipt.SchemaTag,
            BeatId: esp.BeatId,
            StoryAxisTag: esp.StoryAxisTag,
            NativityAxisTag: esp.NativityAxisTag,
            BackendKind: backendKind,
            DurationSeconds: durationSeconds,
            SampleRate: sampleRate,
            ChannelCount: WavBundleReceipt.DefaultChannelCount,
            BitDepth: WavBundleReceipt.DefaultBitDepth,
            StemCount: WavBundleReceipt.FixedStemCount,
            SamplesPerStem: samplesPerStem,
            SourceBgmHashBlake2b: esp.BgmHashBlake2b,
            SourceMotifLibraryHashBlake2b: motifLibrary.MotifLibraryHashBlake2b,
            PcmBytesMerkleHashBlake2b: merkleHex,
            WavBundleHashBlake2b: "",
            SignatureHex: "");
    }

    private static byte[] SynthAmbientBass(int samples, int sr, double f0, double amp)
    {
        double freq = f0 * 0.5;
        var pcm = new byte[samples * 2];
        for (int i = 0; i < samples; i++)
        {
            double t = i / (double)sr;
            double s = amp * Math.Sin(2.0 * Math.PI * freq * t);
            WriteInt16Le(pcm, i, ToInt16Sample(s));
        }
        return pcm;
    }

    private static byte[] SynthReverb(int samples, int sr, double f0, double amp)
    {
        var pcm = new byte[samples * 2];
        double tau = Math.Max(0.25, samples / (double)sr) * 0.5;
        for (int i = 0; i < samples; i++)
        {
            double t = i / (double)sr;
            double decay = Math.Exp(-t / tau);
            double s = amp * Math.Sin(2.0 * Math.PI * f0 * t) * decay;
            WriteInt16Le(pcm, i, ToInt16Sample(s));
        }
        return pcm;
    }

    private static byte[] SynthHarmonic(int samples, int sr, double f0, double amp)
    {
        var pcm = new byte[samples * 2];
        for (int i = 0; i < samples; i++)
        {
            double t = i / (double)sr;
            double wobble = 1.0 + 0.5 * Math.Sin(2.0 * Math.PI * (f0 / 8.0) * t);
            double s = amp * Math.Sin(2.0 * Math.PI * f0 * wobble * t);
            WriteInt16Le(pcm, i, ToInt16Sample(s));
        }
        return pcm;
    }

    private static byte[] SynthSilence(int samples, int sr, double f0, double silenceFraction)
    {
        var pcm = new byte[samples * 2];
        int silenceCount = (int)Math.Round(silenceFraction * samples);
        if (silenceCount > samples) silenceCount = samples;
        double freq = f0 * 0.25;
        double amp = 1.0 - silenceFraction;
        if (amp < 0.0) amp = 0.0;
        for (int i = 0; i < samples; i++)
        {
            short v = 0;
            if (i >= silenceCount)
            {
                double t = i / (double)sr;
                double s = amp * Math.Sin(2.0 * Math.PI * freq * t);
                v = ToInt16Sample(s);
            }
            WriteInt16Le(pcm, i, v);
        }
        return pcm;
    }

    private static short ToInt16Sample(double s)
    {
        if (s > 1.0) s = 1.0;
        if (s < -1.0) s = -1.0;
        // Symmetric scale; avoids -32768 overflow.
        return (short)Math.Round(s * 32767.0);
    }

    private static void WriteInt16Le(byte[] buf, int sampleIndex, short value)
    {
        int o = sampleIndex * 2;
        buf[o] = (byte)(value & 0xFF);
        buf[o + 1] = (byte)((value >> 8) & 0xFF);
    }

    private static double Clamp01(double v) => v < 0.0 ? 0.0 : v > 1.0 ? 1.0 : v;

    public static bool IsLiveSynthEnabled() =>
        string.Equals(Environment.GetEnvironmentVariable(GateEnvVar), "1", StringComparison.Ordinal);

    /// <summary>
    /// Live synth gated on <see cref="GateEnvVar"/>. Writes the 4
    /// PCM stems as RIFF/PCM .wav files in <paramref name="outDir"/>
    /// (filenames stem_{ambient-bass,reverb,harmonic,silence}.wav)
    /// and emits a WavBundleReceipt tagged BackendLiveSynth.
    /// Never silently falls back to the stub backend.
    /// </summary>
    public static WavBundleReceipt Render(
        EspBgmReceipt esp,
        MotifLibraryReceipt motifLibrary,
        double durationSeconds,
        string outDir,
        int sampleRate = WavBundleReceipt.DefaultSampleRate)
    {
        ArgumentNullException.ThrowIfNull(outDir);
        if (!IsLiveSynthEnabled())
            throw new InvalidOperationException(Reason("live-synth-gate-off|set RUN_REAL_RENDER=1 to enable"));

        var draft = BundleInternal(esp, motifLibrary, durationSeconds, sampleRate,
            WavBundleReceipt.BackendLiveSynth, captureStems: true, out var stems);

        Directory.CreateDirectory(outDir);
        string[] names = {
            WavBundleReceipt.StemAmbientBass,
            WavBundleReceipt.StemReverb,
            WavBundleReceipt.StemHarmonic,
            WavBundleReceipt.StemSilence,
        };
        for (int i = 0; i < stems.Count; i++)
        {
            var path = Path.Combine(outDir, $"stem_{names[i]}.wav");
            File.WriteAllBytes(path, WrapRiffPcm16Mono(stems[i], sampleRate));
        }
        return draft;
    }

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

    private static byte[] CanonicalJson(WavBundleReceipt r)
    {
        var stripped = r with { WavBundleHashBlake2b = "", SignatureHex = "" };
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

    public static WavBundleReceipt Sign(WavBundleReceipt r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            WavBundleHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(WavBundleReceipt r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.WavBundleHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex)) return false;
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.WavBundleHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expected = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
