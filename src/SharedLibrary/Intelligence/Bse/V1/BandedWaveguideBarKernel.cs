// Bharat Cinema OS - Phase D5.2 - BandedWaveguideBarKernel.
//
// Pure-static deterministic banded-waveguide synthesiser for
// bar / membrane percussion (tabla, mridangam). This IS the
// algorithm STK's `BandedWG` + `Mridangam` classes implement in
// C++; we anchor it in pure C# so the contract is replayable
// BEFORE the C++ bridge (D5.3) lands.
//
// Algorithm (per Essl & Cook "Banded Waveguides" + Raman 1934
// modal analysis of Indian drums):
//
//   1) Per instrument tag, look up a frozen MODAL PRESET BANK
//      of K (ratio_k, gain_k, decay_k) triples encoding the
//      near-harmonic modes of the drum head (tabla baya/dayan
//      with central syahi loading is famously near-harmonic
//      at 1, 2, 3, 4, 5; mridangam likewise).
//   2) For each mode k:
//        L_k    = round(SR / (f0 * ratio_k))    (delay length)
//        seed_k = SplitMix64(seed ⊕ instrument ⊕ SR ⊕ f0 ⊕ k)
//        d_k[]  = noise burst ∈ [-1, +1) length L_k
//   3) For each output sample n ∈ [0, N):
//        y_total = 0
//        For each mode k:
//          y_k = ( d_k[(n-L_k  +L_k) mod L_k]
//                + d_k[(n-L_k-1+L_k) mod L_k] ) * 0.5 * decay_k
//          d_k[n mod L_k] = y_k
//          y_total += gain_k * y_k
//        y_total *= (1 / Σ gain_k)        — gain-normalised
//        int16 PCM = round(clamp(y_total) * 32767), little-
//        endian, mono.
//
// All math: doubles + integers; no platform RNG; no DateTime;
// no allocation in the hot loop beyond the output buffer and
// the per-mode delay lines. Bit-identical across OS/arch.
//
// Reason-trace Ns = "rcos.bse.banded.bar".

namespace SharedLibrary.Intelligence.Bse.V1;

using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using SharedLibrary.Intelligence.VideoLab;

public static class BandedWaveguideBarKernel
{
    public const string Ns                  = "rcos.bse.banded.bar";
    public const int    DefaultSampleRateHz = 48000;
    public const double MinFundamentalHz    = 20.0;
    public const double MaxFundamentalHz    = 4000.0;   // headroom for ratio up to 5.04 at SR≥48000
    public const int    MinSampleRateHz     = 8000;
    public const int    MaxSampleRateHz     = 96000;
    public const double MinDurationSeconds  = 0.05;
    public const double MaxDurationSeconds  = 600.0;

    /// <summary>One mode of a frozen drum modal-bank preset.</summary>
    private sealed record Mode(double Ratio, double Gain, double Decay);

    // Frozen modal presets. Treat these as locked physical
    // constants: changing any value here ⇒ different PCM hash ⇒
    // every existing fixture breaks.
    private static readonly IReadOnlyDictionary<string, Mode[]> Presets =
        new Dictionary<string, Mode[]>(StringComparer.Ordinal)
        {
            ["tabla"] = new[]
            {
                new Mode(1.00, 1.00, 0.9985),
                new Mode(2.00, 0.85, 0.9978),
                new Mode(3.00, 0.70, 0.9970),
                new Mode(4.00, 0.55, 0.9960),
                new Mode(5.00, 0.40, 0.9950),
            },
            ["mridangam"] = new[]
            {
                new Mode(1.00, 1.00, 0.9982),
                new Mode(2.01, 0.80, 0.9975),
                new Mode(3.02, 0.65, 0.9965),
                new Mode(4.03, 0.50, 0.9955),
                new Mode(5.04, 0.35, 0.9945),
            },
        };

    /// <summary>
    /// Pure deterministic PCM synthesis. Returns 16-bit signed
    /// little-endian mono bytes; length == sampleCount * 2.
    /// </summary>
    public static byte[] Synth(
        string instrumentTag,
        double fundamentalHz,
        double durationSeconds,
        int    sampleRateHz = DefaultSampleRateHz,
        long   seed         = 4242L)
    {
        var modes = ValidateAndResolve(instrumentTag, fundamentalHz, durationSeconds, sampleRateHz);

        int sampleCount = (int)Math.Round(sampleRateHz * durationSeconds, MidpointRounding.AwayFromZero);
        if (sampleCount <= 0)
            throw new InvalidOperationException($"{Ns}|sample-count-non-positive|{sampleCount}");

        int K = modes.Length;
        var delays = new double[K][];
        var Ls     = new int[K];
        double gainSum = 0.0;

        for (int k = 0; k < K; k++)
        {
            double f_k = fundamentalHz * modes[k].Ratio;
            if (f_k * 2.0 > sampleRateHz)
                throw new InvalidOperationException($"{Ns}|mode-above-nyquist|mode={k}|f={f_k}|SR={sampleRateHz}");
            int L_k = (int)Math.Round(sampleRateHz / f_k, MidpointRounding.AwayFromZero);
            if (L_k < 2)
                throw new InvalidOperationException($"{Ns}|delay-line-too-short|mode={k}|L={L_k}");
            Ls[k]     = L_k;
            delays[k] = new double[L_k];

            ulong state = SeedMix(seed, instrumentTag, sampleRateHz, fundamentalHz, k);
            for (int i = 0; i < L_k; i++)
                delays[k][i] = NextNoise(ref state);

            gainSum += modes[k].Gain;
        }
        double invGainSum = 1.0 / gainSum;

        var pcm = new byte[sampleCount * 2];
        int idx = 0;
        for (int n = 0; n < sampleCount; n++)
        {
            double yTotal = 0.0;
            for (int k = 0; k < K; k++)
            {
                int L  = Ls[k];
                int i0 = ((n - L)     % L + L) % L;
                int i1 = ((n - L - 1) % L + L) % L;
                double y_k = (delays[k][i0] + delays[k][i1]) * 0.5 * modes[k].Decay;
                delays[k][n % L] = y_k;
                yTotal += modes[k].Gain * y_k;
            }
            yTotal *= invGainSum;

            double clamped = yTotal > 1.0 ? 1.0 : (yTotal < -1.0 ? -1.0 : yTotal);
            short s = (short)Math.Round(clamped * 32767.0, MidpointRounding.AwayFromZero);
            BinaryPrimitives.WriteInt16LittleEndian(pcm.AsSpan(idx, 2), s);
            idx += 2;
        }
        return pcm;
    }

    /// <summary>
    /// Pure kernel. Synthesises the PCM, hashes it, returns an
    /// unsigned <see cref="BandedBarSample"/>. Caller signs via
    /// <see cref="Sign"/> + verifies via <see cref="Verify"/>.
    /// Returns BOTH the receipt and the bytes — bytes are NOT in
    /// the receipt itself (the hash pins them).
    /// </summary>
    public static (BandedBarSample Receipt, byte[] PcmBytes) Bundle(
        string instrumentTag,
        double fundamentalHz,
        double durationSeconds,
        int    sampleRateHz = DefaultSampleRateHz,
        long   seed         = 4242L)
    {
        var pcm = Synth(instrumentTag, fundamentalHz, durationSeconds, sampleRateHz, seed);
        var pcmHash = Convert.ToHexString(Blake2bHash.Hash(pcm, 32).Digest);
        int sampleCount = pcm.Length / 2;
        int modeCount   = Presets[instrumentTag].Length;

        var receipt = new BandedBarSample(
            Schema:              BandedBarSample.SchemaTag,
            InstrumentTag:       instrumentTag,
            FundamentalHz:       fundamentalHz,
            DurationSeconds:     durationSeconds,
            SampleRateHz:        sampleRateHz,
            Seed:                seed,
            ModeCount:           modeCount,
            SampleCount:         sampleCount,
            PcmByteLength:       pcm.LongLength,
            PcmBytesHashBlake2b: pcmHash,
            ReceiptHashBlake2b:  "",
            SignatureHex:        "");

        return (receipt, pcm);
    }

    public static BandedBarSample Sign(
        BandedBarSample r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        var bytes = CanonicalJson(r);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            ReceiptHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex       = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(BandedBarSample r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.ReceiptHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex))       return false;
        var bytes = CanonicalJson(r);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.ReceiptHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expected = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    /// <summary>Cryptographically check that a (receipt, bytes) pair belong together.</summary>
    public static bool VerifyBytes(BandedBarSample r, byte[] pcm)
    {
        ArgumentNullException.ThrowIfNull(r);
        ArgumentNullException.ThrowIfNull(pcm);
        if (pcm.LongLength != r.PcmByteLength) return false;
        var hashHex = Convert.ToHexString(Blake2bHash.Hash(pcm, 32).Digest);
        return string.Equals(hashHex, r.PcmBytesHashBlake2b, StringComparison.OrdinalIgnoreCase);
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";

    /// <summary>Test-only / orchestrator-only: known modal preset count.</summary>
    public static int ModeCountFor(string instrumentTag)
    {
        if (!Presets.TryGetValue(instrumentTag, out var modes))
            throw new InvalidOperationException($"{Ns}|unknown-instrument|{instrumentTag}");
        return modes.Length;
    }

    // ─── validation ─────────────────────────────────────────────

    private static Mode[] ValidateAndResolve(
        string instrumentTag, double fundamentalHz, double durationSeconds, int sampleRateHz)
    {
        if (string.IsNullOrWhiteSpace(instrumentTag))
            throw new InvalidOperationException($"{Ns}|instrument-tag-empty");
        if (!Presets.TryGetValue(instrumentTag, out var modes))
            throw new InvalidOperationException($"{Ns}|unknown-instrument|{instrumentTag}");
        if (double.IsNaN(fundamentalHz) || double.IsInfinity(fundamentalHz)
            || fundamentalHz < MinFundamentalHz || fundamentalHz > MaxFundamentalHz)
            throw new InvalidOperationException($"{Ns}|fundamental-out-of-range|{fundamentalHz}");
        if (double.IsNaN(durationSeconds) || double.IsInfinity(durationSeconds)
            || durationSeconds < MinDurationSeconds || durationSeconds > MaxDurationSeconds)
            throw new InvalidOperationException($"{Ns}|duration-out-of-range|{durationSeconds}");
        if (sampleRateHz < MinSampleRateHz || sampleRateHz > MaxSampleRateHz)
            throw new InvalidOperationException($"{Ns}|sample-rate-out-of-range|{sampleRateHz}");
        return modes;
    }

    // ─── deterministic PRNG ─────────────────────────────────────

    /// <summary>
    /// SplitMix64-style seed mixing per mode. Folds in seed,
    /// instrument tag, SR, f0 and mode index so every axis (incl.
    /// which mode) produces independent deterministic noise.
    /// </summary>
    private static ulong SeedMix(long seed, string instrumentTag, int sampleRateHz, double f0, int modeIndex)
    {
        unchecked
        {
            ulong x = (ulong)seed;
            x ^= 0x9E3779B97F4A7C15UL;
            x = SplitMix(x);
            foreach (var c in instrumentTag) x = SplitMix(x ^ c);
            x = SplitMix(x ^ (ulong)sampleRateHz);
            x = SplitMix(x ^ (ulong)BitConverter.DoubleToInt64Bits(f0));
            x = SplitMix(x ^ (ulong)(modeIndex + 1));
            if (x == 0UL) x = 0xDEADBEEFCAFEF00DUL;
            return x;
        }
    }

    private static ulong SplitMix(ulong x)
    {
        unchecked
        {
            x = (x ^ (x >> 30)) * 0xBF58476D1CE4E5B9UL;
            x = (x ^ (x >> 27)) * 0x94D049BB133111EBUL;
            return x ^ (x >> 31);
        }
    }

    /// <summary>xorshift64* one step → noise in [-1, +1).</summary>
    private static double NextNoise(ref ulong state)
    {
        unchecked
        {
            state ^= state << 13;
            state ^= state >> 7;
            state ^= state << 17;
            double u = (state >> 11) * (1.0 / 9007199254740992.0);
            return u * 2.0 - 1.0;
        }
    }

    // ─── canonical JSON for signer ──────────────────────────────

    private static byte[] CanonicalJson(BandedBarSample r)
    {
        var stripped = r with { ReceiptHashBlake2b = "", SignatureHex = "" };
        var opts = new JsonSerializerOptions
        {
            WriteIndented        = false,
            PropertyNamingPolicy = null,
            DictionaryKeyPolicy  = null,
        };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
            JsonSerializer.Serialize(w, stripped, opts);
        return ms.ToArray();
    }
}
