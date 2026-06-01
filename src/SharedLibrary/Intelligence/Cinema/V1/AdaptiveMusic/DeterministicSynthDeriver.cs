// Bharat Cinema OS - Phase D. Deterministic synth backend (CLR-only).
// Pure-static. Renders int16 PCM from signed motif intervals scaled
// by signed orchestration stem gains. Acts as a stand-in for the
// FluidSynth / JUCE wire promised in Phase D DoD #4. Audio-bytes-
// deterministic-on-replay is satisfied here today; the real backend
// is gated to Phase A executors. Reason-trace cinema.music.synth.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Cinema.V1.AdaptiveMusic;

public static class DeterministicSynthDeriver
{
    public const string Ns = "cinema.music.synth";

    public const int SampleRateHz = 16000;
    public const int SamplesPerNote = 128;

    public static DeterministicSynthReceipt Derive(
        CinemaOsRequest request,
        MotifEngineReceipt motif,
        OrchestrationEngineReceipt orchestration)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(motif);
        ArgumentNullException.ThrowIfNull(orchestration);
        if (string.IsNullOrEmpty(request.RequestHashBlake2b))     throw new InvalidOperationException(Reason("request-unsigned"));
        if (string.IsNullOrEmpty(motif.MotifHashBlake2b))         throw new InvalidOperationException(Reason("motif-unsigned"));
        if (string.IsNullOrEmpty(orchestration.OrchestrationHashBlake2b)) throw new InvalidOperationException(Reason("orchestration-unsigned"));

        int[] intervals = ParseIntervals(motif.IntervalsCsv);
        int rootMidi = motif.RootMidi;

        // Global gain = melody stem * (1 - silence). Determined entirely
        // by signed orchestration values.
        double globalGain = Math.Clamp(
            orchestration.MelodyGain * (1.0 - orchestration.SilenceRatio),
            0.0, 1.0);

        int totalSamples = intervals.Length * SamplesPerNote;
        byte[] pcm = new byte[totalSamples * 2];
        for (int n = 0; n < intervals.Length; n++)
        {
            double freq = MidiToHz(rootMidi + intervals[n]);
            int baseIdx = n * SamplesPerNote;
            for (int i = 0; i < SamplesPerNote; i++)
            {
                double t = (double)i / SampleRateHz;
                double sample = Math.Sin(2.0 * Math.PI * freq * t) * globalGain;
                short s16 = (short)Math.Clamp((int)Math.Round(sample * short.MaxValue), short.MinValue, short.MaxValue);
                int byteIdx = (baseIdx + i) * 2;
                pcm[byteIdx]     = (byte)(s16 & 0xFF);
                pcm[byteIdx + 1] = (byte)((s16 >> 8) & 0xFF);
            }
        }

        var pcmHash = Blake2bHash.Hash(pcm, 32);

        return new DeterministicSynthReceipt(
            Schema: DeterministicSynthReceipt.SchemaTag,
            JobId: request.JobId,
            SampleRateHz: SampleRateHz,
            SampleCount: totalSamples,
            PcmBytesHashBlake2b: Convert.ToHexString(pcmHash.Digest),
            SourceMotifHashBlake2b: motif.MotifHashBlake2b,
            SourceOrchestrationHashBlake2b: orchestration.OrchestrationHashBlake2b,
            SourceRequestHashBlake2b: request.RequestHashBlake2b,
            SynthReceiptHashBlake2b: "",
            SignatureHex: "");
    }

    private static int[] ParseIntervals(string csv)
    {
        if (string.IsNullOrWhiteSpace(csv)) throw new InvalidOperationException(Reason("intervals-empty"));
        var parts = csv.Split(',');
        var ints = new int[parts.Length];
        for (int i = 0; i < parts.Length; i++)
        {
            if (!int.TryParse(parts[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out ints[i]))
                throw new InvalidOperationException(Reason($"intervals-parse|{i}"));
        }
        return ints;
    }

    private static double MidiToHz(int midi) => 440.0 * Math.Pow(2.0, (midi - 69) / 12.0);

    private static byte[] CanonicalJson(DeterministicSynthReceipt r)
    {
        var stripped = r with { SynthReceiptHashBlake2b = "", SignatureHex = "" };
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

    public static DeterministicSynthReceipt Sign(DeterministicSynthReceipt r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            SynthReceiptHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(DeterministicSynthReceipt r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.SynthReceiptHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex)) return false;
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.SynthReceiptHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expected = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
