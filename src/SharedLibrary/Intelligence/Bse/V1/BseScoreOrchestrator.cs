// Bharat Cinema OS - Phase D5.4 - BseScoreOrchestrator.
//
// Deterministic raga/tala → multi-instrument stem mix orchestrator.
// This is the BSE layer that consumers (CinematicService, BgmService
// endpoints, Orchestrator) call once they have decided WHAT to play.
// It composes the D5.1 KarplusStrong string kernel (melody stem) +
// the D5.2 BandedWaveguide drum kernel (tala stem) into a single
// signed mix-down bundle.
//
// Algorithm (locked):
//
//   1) Resolve frozen raga preset → SwaraRatios[] over Sa = 261.6256
//      Hz (C4 reference). For an N-second piece at T tempo, emit
//      noteCount = round(T/60 * N / NoteDensity) notes, where each
//      note picks SwaraRatios[deterministicHash(seed,noteIdx) %
//      |SwaraRatios|]. Each note rings on the D5.1 kernel for
//      noteDurationSec at SR.
//
//   2) Resolve frozen tala preset → BeatPattern[] of length cycle.
//      Emit beats at every (tempo/60) Hz — i.e. one beat per
//      (60/tempo) seconds. At beat i, if BeatPattern[i % cycle]
//      is "strike", we trigger a tabla strike on D5.2 kernel.
//
//   3) Render each stem (melodyStem, drumStem) into its own
//      mixSampleCount-long float buffer by adding each note/strike's
//      PCM samples at its sample offset. Convert each stem to int16
//      LE PCM (clamped) for stem-hash pinning.
//
//   4) Final mix: per-stem gain (melody 0.65, drum 0.55) sum, then
//      hard-clamp into int16 LE PCM.
//
//   5) Hash each stem + the final mix; return BseScoreMix receipt
//      with all three hashes + sign with charter triple.
//
// All math: doubles + integers. No platform RNG, no DateTime, no
// allocation in the hot loop beyond the buffers. Bit-identical
// across OS/arch.
//
// Reason-trace Ns = "rcos.bse.score.mix".

namespace SharedLibrary.Intelligence.Bse.V1;

using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using SharedLibrary.Intelligence.VideoLab;

public static class BseScoreOrchestrator
{
    public const string Ns                  = "rcos.bse.score.mix";
    public const int    DefaultSampleRateHz = 48000;
    public const double SaHz                = 261.6256;   // C4 reference
    public const double MelodyGain          = 0.65;
    public const double DrumGain            = 0.55;
    public const double NoteDurationSeconds = 0.45;       // each plucked note rings 450ms
    public const double DrumDurationSeconds = 0.20;       // each tabla strike rings 200ms
    public const double NotesPerSecond      = 2.0;        // melody density
    public const double MinTempoBpm         = 30.0;
    public const double MaxTempoBpm         = 240.0;
    public const double MinDurationSeconds  = 0.50;
    public const double MaxDurationSeconds  = 600.0;

    // Frozen swara presets (just-intonation ratios from Sa).
    // Locked as physical constants: changing any value breaks
    // every fixture that depends on the raga.
    private static readonly IReadOnlyDictionary<string, double[]> Ragas =
        new Dictionary<string, double[]>(StringComparer.Ordinal)
        {
            // Yaman: S R G♯ M♯ P D N — uses Pa, Ma teevra, all natural others.
            ["yaman"]  = new[] { 1.0, 9.0/8.0, 5.0/4.0, 45.0/32.0, 3.0/2.0, 27.0/16.0, 15.0/8.0 },
            // Bhairavi: S R♭ G♭ M P D♭ N♭ — all komal swaras except Pa, Sa.
            ["bhairavi"] = new[] { 1.0, 16.0/15.0, 6.0/5.0, 4.0/3.0, 3.0/2.0, 8.0/5.0, 9.0/5.0 },
        };

    // Frozen tala preset patterns: 1 = sam/strike, 0 = silence.
    private static readonly IReadOnlyDictionary<string, byte[]> Talas =
        new Dictionary<string, byte[]>(StringComparer.Ordinal)
        {
            // Teentaal 16-beat cycle, claps on 1, 5, 13 (taali); rest on 9 (khali);
            // express here as on-beats vs off-beats (every beat strikes except khali).
            ["teentaal"] = new byte[]
            {
                1,1,1,1,  1,1,1,1,  0,1,1,1,  1,1,1,1
            },
            // Roopak 7-beat cycle, claps on 1 (khali), 4, 6.
            ["roopak"] = new byte[]
            {
                0,1,1, 1,1, 1,1
            },
        };

    public static BseScoreMix Render(
        string ragaTag,
        string talaTag,
        double tempoBpm,
        double durationSeconds,
        int    sampleRateHz = DefaultSampleRateHz,
        long   seed         = 4242L)
    {
        var (raga, tala) = ValidateAndResolve(ragaTag, talaTag, tempoBpm, durationSeconds, sampleRateHz);

        int sampleCount = (int)Math.Round(sampleRateHz * durationSeconds, MidpointRounding.AwayFromZero);
        var melodyMix   = new double[sampleCount];
        var drumMix     = new double[sampleCount];

        // ─── melody (sitar via D5.1) ──────────────────────────
        int noteCount = Math.Max(1, (int)Math.Round(NotesPerSecond * durationSeconds, MidpointRounding.AwayFromZero));
        double noteSpacing = durationSeconds / noteCount;
        for (int i = 0; i < noteCount; i++)
        {
            ulong h     = NoteSelectHash(seed, i);
            int   swara = (int)(h % (ulong)raga.Length);
            double f0   = SaHz * raga[swara];

            // each note lasts NoteDurationSeconds but never overruns the timeline
            double remaining = durationSeconds - i * noteSpacing;
            double noteDur   = Math.Min(NoteDurationSeconds, remaining);
            if (noteDur < KarplusStrongStringKernel.MinDurationSeconds) continue;

            var pcm = KarplusStrongStringKernel.Synth(
                instrumentTag:   "sitar",
                fundamentalHz:   f0,
                durationSeconds: noteDur,
                sampleRateHz:    sampleRateHz,
                decayPerSample:  KarplusStrongStringKernel.DefaultDecay,
                seed:            unchecked((long)NoteVoiceHash(seed, i)));

            int offsetSample = (int)Math.Round(i * noteSpacing * sampleRateHz, MidpointRounding.AwayFromZero);
            MixInto(melodyMix, pcm, offsetSample);
        }

        // ─── drum (tabla via D5.2) ────────────────────────────
        double beatSpacing = 60.0 / tempoBpm;                 // seconds
        int    beatCount   = (int)Math.Floor(durationSeconds / beatSpacing);
        int    actualBeats = 0;
        for (int i = 0; i < beatCount; i++)
        {
            if (tala[i % tala.Length] == 0) continue;
            actualBeats++;

            double remaining = durationSeconds - i * beatSpacing;
            double drumDur   = Math.Min(DrumDurationSeconds, remaining);
            if (drumDur < BandedWaveguideBarKernel.MinDurationSeconds) continue;

            var pcm = BandedWaveguideBarKernel.Synth(
                instrumentTag:   "tabla",
                fundamentalHz:   146.8324,                    // D3-ish baya
                durationSeconds: drumDur,
                sampleRateHz:    sampleRateHz,
                seed:            unchecked((long)BeatVoiceHash(seed, i)));

            int offsetSample = (int)Math.Round(i * beatSpacing * sampleRateHz, MidpointRounding.AwayFromZero);
            MixInto(drumMix, pcm, offsetSample);
        }

        // ─── materialise stems + final mix ────────────────────
        var melodyPcm = ToInt16Pcm(melodyMix);
        var drumPcm   = ToInt16Pcm(drumMix);
        var finalPcm  = MixDown(melodyMix, drumMix);

        var melodyHash = Convert.ToHexString(Blake2bHash.Hash(melodyPcm, 32).Digest);
        var drumHash   = Convert.ToHexString(Blake2bHash.Hash(drumPcm,   32).Digest);
        var finalHash  = Convert.ToHexString(Blake2bHash.Hash(finalPcm,  32).Digest);

        return new BseScoreMix(
            Schema:                BseScoreMix.SchemaTag,
            RagaTag:               ragaTag,
            TalaTag:               talaTag,
            TempoBpm:              tempoBpm,
            DurationSeconds:       durationSeconds,
            SampleRateHz:          sampleRateHz,
            Seed:                  seed,
            NoteCount:             noteCount,
            BeatCount:             actualBeats,
            SampleCount:           sampleCount,
            PcmByteLength:         finalPcm.LongLength,
            MelodyStemHashBlake2b: melodyHash,
            DrumStemHashBlake2b:   drumHash,
            PcmBytesHashBlake2b:   finalHash,
            ReceiptHashBlake2b:    "",
            SignatureHex:          "");
    }

    /// <summary>Render and ALSO return the final mixed PCM bytes.</summary>
    public static (BseScoreMix Receipt, byte[] FinalPcm) Bundle(
        string ragaTag,
        string talaTag,
        double tempoBpm,
        double durationSeconds,
        int    sampleRateHz = DefaultSampleRateHz,
        long   seed         = 4242L)
    {
        var receipt = Render(ragaTag, talaTag, tempoBpm, durationSeconds, sampleRateHz, seed);
        // Re-derive final PCM deterministically; identical bytes.
        var pcm = RenderFinalPcmOnly(ragaTag, talaTag, tempoBpm, durationSeconds, sampleRateHz, seed);
        if (!string.Equals(Convert.ToHexString(Blake2bHash.Hash(pcm, 32).Digest), receipt.PcmBytesHashBlake2b, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException($"{Ns}|bundle-redrive-mismatch");
        return (receipt, pcm);
    }

    public static BseScoreMix Sign(BseScoreMix r, BigInteger d, BigInteger eExp, BigInteger n)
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

    public static bool Verify(BseScoreMix r, BigInteger eExp, BigInteger n)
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

    /// <summary>Test-only / orchestrator-only accessor for the locked raga set.</summary>
    public static int SwaraCountFor(string ragaTag)
    {
        if (!Ragas.TryGetValue(ragaTag, out var swaras))
            throw new InvalidOperationException($"{Ns}|unknown-raga|{ragaTag}");
        return swaras.Length;
    }

    /// <summary>Test-only / orchestrator-only accessor for the locked tala set.</summary>
    public static int TalaCycleLength(string talaTag)
    {
        if (!Talas.TryGetValue(talaTag, out var beats))
            throw new InvalidOperationException($"{Ns}|unknown-tala|{talaTag}");
        return beats.Length;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";

    // ─── validation ─────────────────────────────────────────────

    private static (double[] Raga, byte[] Tala) ValidateAndResolve(
        string ragaTag, string talaTag, double tempoBpm, double durationSeconds, int sampleRateHz)
    {
        if (string.IsNullOrWhiteSpace(ragaTag))
            throw new InvalidOperationException($"{Ns}|raga-tag-empty");
        if (string.IsNullOrWhiteSpace(talaTag))
            throw new InvalidOperationException($"{Ns}|tala-tag-empty");
        if (!Ragas.TryGetValue(ragaTag, out var raga))
            throw new InvalidOperationException($"{Ns}|unknown-raga|{ragaTag}");
        if (!Talas.TryGetValue(talaTag, out var tala))
            throw new InvalidOperationException($"{Ns}|unknown-tala|{talaTag}");
        if (double.IsNaN(tempoBpm) || double.IsInfinity(tempoBpm)
            || tempoBpm < MinTempoBpm || tempoBpm > MaxTempoBpm)
            throw new InvalidOperationException($"{Ns}|tempo-out-of-range|{tempoBpm}");
        if (double.IsNaN(durationSeconds) || double.IsInfinity(durationSeconds)
            || durationSeconds < MinDurationSeconds || durationSeconds > MaxDurationSeconds)
            throw new InvalidOperationException($"{Ns}|duration-out-of-range|{durationSeconds}");
        if (sampleRateHz < KarplusStrongStringKernel.MinSampleRateHz
            || sampleRateHz > KarplusStrongStringKernel.MaxSampleRateHz)
            throw new InvalidOperationException($"{Ns}|sample-rate-out-of-range|{sampleRateHz}");
        return (raga, tala);
    }

    // ─── mix helpers ────────────────────────────────────────────

    private static void MixInto(double[] buf, byte[] pcm, int offsetSample)
    {
        int samples = pcm.Length / 2;
        for (int i = 0; i < samples; i++)
        {
            int dst = offsetSample + i;
            if (dst < 0 || dst >= buf.Length) continue;
            short s = BinaryPrimitives.ReadInt16LittleEndian(pcm.AsSpan(i * 2, 2));
            buf[dst] += s * (1.0 / 32767.0);
        }
    }

    private static byte[] ToInt16Pcm(double[] mix)
    {
        var pcm = new byte[mix.Length * 2];
        for (int i = 0; i < mix.Length; i++)
        {
            double v = mix[i];
            double c = v > 1.0 ? 1.0 : (v < -1.0 ? -1.0 : v);
            short s = (short)Math.Round(c * 32767.0, MidpointRounding.AwayFromZero);
            BinaryPrimitives.WriteInt16LittleEndian(pcm.AsSpan(i * 2, 2), s);
        }
        return pcm;
    }

    private static byte[] MixDown(double[] melody, double[] drum)
    {
        int n = melody.Length;
        var pcm = new byte[n * 2];
        for (int i = 0; i < n; i++)
        {
            double v = melody[i] * MelodyGain + drum[i] * DrumGain;
            double c = v > 1.0 ? 1.0 : (v < -1.0 ? -1.0 : v);
            short s = (short)Math.Round(c * 32767.0, MidpointRounding.AwayFromZero);
            BinaryPrimitives.WriteInt16LittleEndian(pcm.AsSpan(i * 2, 2), s);
        }
        return pcm;
    }

    // Deterministic re-derive of just the final PCM (no allocations
    // outside the buffers). Mirrors Render's mixing path exactly.
    private static byte[] RenderFinalPcmOnly(
        string ragaTag, string talaTag, double tempoBpm, double durationSeconds, int sampleRateHz, long seed)
    {
        var (raga, tala) = ValidateAndResolve(ragaTag, talaTag, tempoBpm, durationSeconds, sampleRateHz);
        int sampleCount = (int)Math.Round(sampleRateHz * durationSeconds, MidpointRounding.AwayFromZero);
        var melodyMix = new double[sampleCount];
        var drumMix   = new double[sampleCount];

        int noteCount = Math.Max(1, (int)Math.Round(NotesPerSecond * durationSeconds, MidpointRounding.AwayFromZero));
        double noteSpacing = durationSeconds / noteCount;
        for (int i = 0; i < noteCount; i++)
        {
            ulong h     = NoteSelectHash(seed, i);
            int   swara = (int)(h % (ulong)raga.Length);
            double f0   = SaHz * raga[swara];
            double remaining = durationSeconds - i * noteSpacing;
            double noteDur   = Math.Min(NoteDurationSeconds, remaining);
            if (noteDur < KarplusStrongStringKernel.MinDurationSeconds) continue;
            var pcm = KarplusStrongStringKernel.Synth(
                "sitar", f0, noteDur, sampleRateHz,
                KarplusStrongStringKernel.DefaultDecay,
                unchecked((long)NoteVoiceHash(seed, i)));
            int offsetSample = (int)Math.Round(i * noteSpacing * sampleRateHz, MidpointRounding.AwayFromZero);
            MixInto(melodyMix, pcm, offsetSample);
        }

        double beatSpacing = 60.0 / tempoBpm;
        int beatCount = (int)Math.Floor(durationSeconds / beatSpacing);
        for (int i = 0; i < beatCount; i++)
        {
            if (tala[i % tala.Length] == 0) continue;
            double remaining = durationSeconds - i * beatSpacing;
            double drumDur   = Math.Min(DrumDurationSeconds, remaining);
            if (drumDur < BandedWaveguideBarKernel.MinDurationSeconds) continue;
            var pcm = BandedWaveguideBarKernel.Synth(
                "tabla", 146.8324, drumDur, sampleRateHz,
                unchecked((long)BeatVoiceHash(seed, i)));
            int offsetSample = (int)Math.Round(i * beatSpacing * sampleRateHz, MidpointRounding.AwayFromZero);
            MixInto(drumMix, pcm, offsetSample);
        }

        return MixDown(melodyMix, drumMix);
    }

    // ─── deterministic per-note / per-beat hashes ───────────────

    private static ulong NoteSelectHash(long seed, int noteIdx)
    {
        unchecked
        {
            ulong x = (ulong)seed ^ 0xA5A5A5A5A5A5A5A5UL;
            x = SplitMix(x ^ (ulong)(noteIdx + 1));
            return x;
        }
    }

    private static ulong NoteVoiceHash(long seed, int noteIdx)
    {
        unchecked
        {
            ulong x = (ulong)seed ^ 0x5A5A5A5A5A5A5A5AUL;
            x = SplitMix(x ^ (ulong)(noteIdx + 1));
            return x;
        }
    }

    private static ulong BeatVoiceHash(long seed, int beatIdx)
    {
        unchecked
        {
            ulong x = (ulong)seed ^ 0xC3C3C3C3C3C3C3C3UL;
            x = SplitMix(x ^ (ulong)(beatIdx + 1));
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

    // ─── canonical JSON for signer ──────────────────────────────

    private static byte[] CanonicalJson(BseScoreMix r)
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
