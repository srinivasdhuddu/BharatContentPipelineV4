// Bharat Cinema OS - Phase D5.1 - KarplusStrongStringKernel.
//
// Pure-static deterministic digital-waveguide plucked-string
// synthesiser. This IS the algorithm STK's `Plucked` class
// implements in C++; we anchor it in pure C# so the contract is
// replayable BEFORE the C++ bridge (D5.3) lands. The native bridge
// will be required to produce bit-identical bytes (to a published
// tolerance) against THIS reference.
//
// Algorithm (per Karplus & Strong 1983 + Jaffe & Smith extension):
//
//   1) Delay-line length L = round(sampleRateHz / fundamentalHz).
//      L must be ≥ 2.
//   2) Initialise delay[0..L-1] with deterministic xorshift64-
//      seeded noise burst ∈ [-1, +1].
//   3) For each output sample n ∈ [0, N):
//        y[n]      = ( d[(n-L  +L) mod L]
//                    + d[(n-L-1+L) mod L] ) * 0.5 * decayPerSample
//        d[n mod L] = y[n]
//      i.e. one-pole lowpass averaging filter at the loop's tap
//      with multiplicative damping. Pure waveguide; no bias.
//   4) int16 PCM = round(clamp(y[n], -1, +1) * 32767), little-
//      endian, mono.
//
// All math uses doubles + invariant-culture-free integers; no
// platform RNG; no DateTime; no allocation in the hot loop beyond
// the output buffer. Bit-identical on x64 / arm64 / Windows / Linux.
//
// Reason-trace Ns = "rcos.bse.waveguide.string".

namespace SharedLibrary.Intelligence.Bse.V1;

using System;
using System.Buffers.Binary;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using SharedLibrary.Intelligence.VideoLab;

public static class KarplusStrongStringKernel
{
    public const string Ns                  = "rcos.bse.waveguide.string";
    public const int    DefaultSampleRateHz = 48000;
    public const double DefaultDecay        = 0.996;
    public const double MinFundamentalHz    = 20.0;
    public const double MaxFundamentalHz    = 8000.0;
    public const int    MinSampleRateHz     = 8000;
    public const int    MaxSampleRateHz     = 96000;
    public const double MinDurationSeconds  = 0.05;
    public const double MaxDurationSeconds  = 600.0;
    public const double MinDecay            = 0.900;
    public const double MaxDecay            = 0.9999999;

    /// <summary>
    /// Pure deterministic PCM synthesis. Returns 16-bit signed
    /// little-endian mono bytes; length == sampleCount * 2.
    /// </summary>
    public static byte[] Synth(
        string instrumentTag,
        double fundamentalHz,
        double durationSeconds,
        int    sampleRateHz   = DefaultSampleRateHz,
        double decayPerSample = DefaultDecay,
        long   seed           = 4242L)
    {
        ValidateArgs(instrumentTag, fundamentalHz, durationSeconds, sampleRateHz, decayPerSample);

        int sampleCount = (int)Math.Round(sampleRateHz * durationSeconds, MidpointRounding.AwayFromZero);
        if (sampleCount <= 0)
            throw new InvalidOperationException($"{Ns}|sample-count-non-positive|{sampleCount}");

        int L = (int)Math.Round(sampleRateHz / fundamentalHz, MidpointRounding.AwayFromZero);
        if (L < 2)
            throw new InvalidOperationException($"{Ns}|delay-line-too-short|L={L}|f0={fundamentalHz}|SR={sampleRateHz}");

        var delay = new double[L];
        ulong state = SeedMix(seed, instrumentTag, sampleRateHz, fundamentalHz, decayPerSample);
        for (int i = 0; i < L; i++)
            delay[i] = NextNoise(ref state); // in [-1, +1)

        var pcm = new byte[sampleCount * 2];
        int idx = 0;
        for (int n = 0; n < sampleCount; n++)
        {
            int  i0 = ((n - L)     % L + L) % L;
            int  i1 = ((n - L - 1) % L + L) % L;
            double y = (delay[i0] + delay[i1]) * 0.5 * decayPerSample;
            delay[n % L] = y;

            double clamped = y > 1.0 ? 1.0 : (y < -1.0 ? -1.0 : y);
            short s = (short)Math.Round(clamped * 32767.0, MidpointRounding.AwayFromZero);
            BinaryPrimitives.WriteInt16LittleEndian(pcm.AsSpan(idx, 2), s);
            idx += 2;
        }
        return pcm;
    }

    /// <summary>
    /// Pure kernel. Synthesises the PCM, hashes it, returns an
    /// unsigned <see cref="WaveguideStringSample"/>. The caller signs
    /// via <see cref="Sign"/> + verifies via <see cref="Verify"/>.
    /// Returns BOTH the receipt and the bytes — bytes are NOT in the
    /// receipt itself (the hash pins them).
    /// </summary>
    public static (WaveguideStringSample Receipt, byte[] PcmBytes) Bundle(
        string instrumentTag,
        double fundamentalHz,
        double durationSeconds,
        int    sampleRateHz   = DefaultSampleRateHz,
        double decayPerSample = DefaultDecay,
        long   seed           = 4242L)
    {
        var pcm = Synth(instrumentTag, fundamentalHz, durationSeconds, sampleRateHz, decayPerSample, seed);
        var pcmHash = Convert.ToHexString(Blake2bHash.Hash(pcm, 32).Digest);
        int sampleCount = pcm.Length / 2;

        var receipt = new WaveguideStringSample(
            Schema:              WaveguideStringSample.SchemaTag,
            InstrumentTag:       instrumentTag,
            FundamentalHz:       fundamentalHz,
            DurationSeconds:     durationSeconds,
            SampleRateHz:        sampleRateHz,
            DecayPerSample:      decayPerSample,
            Seed:                seed,
            SampleCount:         sampleCount,
            PcmByteLength:       pcm.LongLength,
            PcmBytesHashBlake2b: pcmHash,
            ReceiptHashBlake2b:  "",
            SignatureHex:        "");

        return (receipt, pcm);
    }

    public static WaveguideStringSample Sign(
        WaveguideStringSample r, BigInteger d, BigInteger eExp, BigInteger n)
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

    public static bool Verify(WaveguideStringSample r, BigInteger eExp, BigInteger n)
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
    public static bool VerifyBytes(WaveguideStringSample r, byte[] pcm)
    {
        ArgumentNullException.ThrowIfNull(r);
        ArgumentNullException.ThrowIfNull(pcm);
        if (pcm.LongLength != r.PcmByteLength) return false;
        var hashHex = Convert.ToHexString(Blake2bHash.Hash(pcm, 32).Digest);
        return string.Equals(hashHex, r.PcmBytesHashBlake2b, StringComparison.OrdinalIgnoreCase);
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";

    // ─── validation ─────────────────────────────────────────────

    private static void ValidateArgs(
        string instrumentTag, double fundamentalHz, double durationSeconds,
        int sampleRateHz, double decayPerSample)
    {
        if (string.IsNullOrWhiteSpace(instrumentTag))
            throw new InvalidOperationException($"{Ns}|instrument-tag-empty");
        if (double.IsNaN(fundamentalHz) || double.IsInfinity(fundamentalHz)
            || fundamentalHz < MinFundamentalHz || fundamentalHz > MaxFundamentalHz)
            throw new InvalidOperationException($"{Ns}|fundamental-out-of-range|{fundamentalHz}");
        if (double.IsNaN(durationSeconds) || double.IsInfinity(durationSeconds)
            || durationSeconds < MinDurationSeconds || durationSeconds > MaxDurationSeconds)
            throw new InvalidOperationException($"{Ns}|duration-out-of-range|{durationSeconds}");
        if (sampleRateHz < MinSampleRateHz || sampleRateHz > MaxSampleRateHz)
            throw new InvalidOperationException($"{Ns}|sample-rate-out-of-range|{sampleRateHz}");
        if (double.IsNaN(decayPerSample) || double.IsInfinity(decayPerSample)
            || decayPerSample < MinDecay || decayPerSample > MaxDecay)
            throw new InvalidOperationException($"{Ns}|decay-out-of-range|{decayPerSample}");
    }

    // ─── deterministic PRNG ─────────────────────────────────────

    /// <summary>
    /// SplitMix64-style seed mixing so any change to (seed,
    /// instrument, SR, f0, decay) tuple produces a different
    /// noise burst. Pure, no allocation.
    /// </summary>
    private static ulong SeedMix(long seed, string instrumentTag, int sampleRateHz, double f0, double decay)
    {
        unchecked
        {
            ulong x = (ulong)seed;
            x ^= 0x9E3779B97F4A7C15UL;
            x = SplitMix(x);
            foreach (var c in instrumentTag) x = SplitMix(x ^ c);
            x = SplitMix(x ^ (ulong)sampleRateHz);
            x = SplitMix(x ^ (ulong)BitConverter.DoubleToInt64Bits(f0));
            x = SplitMix(x ^ (ulong)BitConverter.DoubleToInt64Bits(decay));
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
            // Map top 53 bits to [0, 1) then to [-1, +1).
            double u = (state >> 11) * (1.0 / 9007199254740992.0);
            return u * 2.0 - 1.0;
        }
    }

    // ─── canonical JSON for signer ──────────────────────────────

    private static byte[] CanonicalJson(WaveguideStringSample r)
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
