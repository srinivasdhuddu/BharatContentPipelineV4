// Bharat Cinema OS - Phase M6 - EspVoiceVerseRenderer.
//
// Pure-static deterministic Telugu voice synthesiser. Mirrors the
// M5 EspMixedBgmRenderer pattern (Mix pure / Render gated /
// Sign+Verify) but produces a SINGLE voice .wav covering one
// Telugu lead-character (or companion / Narrator) verse, together with the
// phoneme onset list bound to the verse text. Output is a
// 22050 Hz mono signed-16-bit LE PCM WAV suitable for ffmpeg
// muxing alongside the M5 mixed BGM master.
//
// Synthesis (deterministic formant stub - opens debt D-VOICE):
//   - Tokenise the trimmed verse text into Unicode letters
//     (matches PhonemeAligner's deterministic rule).
//   - For each letter c, derive a (F0, F1, F2) formant triple via
//     Blake2b("cinema.voice.verse|"+nativity+"|"+embodiment+"|"+c)
//     mapped:
//       F0 in [120, 240] Hz  (voiced fundamental)
//       F1 in [300, 1000] Hz
//       F2 in [800, 2500] Hz
//   - Each phoneme occupies one even time slot of the audio
//     duration. Within slot, render:
//       sample = ( 0.5*sin(2pi F0 t) + 0.3*sin(2pi F1 t)
//                + 0.2*sin(2pi F2 t) ) * hann(t/slot)
//     where t is local-to-slot time. Hann window prevents
//     inter-syllable clicks.
//   - PhonemeOnset times are spread strictly inside (0, durMs)
//     by TimeMs[i] = (i+0.5) * durMs / N, which is what
//     LipsyncTruthGuard consumes (monotonic).
//
// Live IndicTTS path gated on RUN_REAL_TTS=1 (NEW gate variable
// distinct from RUN_REAL_RENDER). Charter never sets it; the
// gated path asserts-throws "live-tts-gate-off". NEVER silent
// stub substitution (vow 8).
//
// Reason-trace Ns = "cinema.voice.verse".

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.Ctve.V1;
using SharedLibrary.Intelligence.PilotStory.V1;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Voice.V1;

public static class EspVoiceVerseRenderer
{
    public const string Ns = "cinema.voice.verse";
    public const string GateEnvVar = "RUN_REAL_TTS";

    public const string DefaultVoiceFileName = "voice.wav";

    private static readonly HashSet<string> AllowedEmbodiments = BuildAllowedEmbodiments();

    private static HashSet<string> BuildAllowedEmbodiments()
    {
        var s = new HashSet<string>(System.StringComparer.Ordinal)
        {
            VoiceVerseReceipt.EmbodimentNarrator,
        };
        foreach (var t in T7VoiceEmbodimentTokens.AllPilotEmbodiments) s.Add(t);
        return s;
    }

    /// <summary>
    /// Pure kernel. Returns (unsigned <see cref="VoiceVerseReceipt"/>,
    /// raw .wav byte payload). Caller signs via <see cref="Sign"/>.
    /// </summary>
    public static (VoiceVerseReceipt Receipt, byte[] WavBytes) Mix(
        string beatId,
        string storyAxisTag,
        string nativityAxisTag,
        string embodimentId,
        string verseText,
        double durationSeconds,
        int sampleRate = VoiceVerseReceipt.CinemaSampleRate)
    {
        if (string.IsNullOrWhiteSpace(beatId))
            throw new InvalidOperationException(Reason("beat-id-empty"));
        if (string.IsNullOrWhiteSpace(storyAxisTag))
            throw new InvalidOperationException(Reason("story-axis-tag-empty"));
        if (string.IsNullOrWhiteSpace(nativityAxisTag))
            throw new InvalidOperationException(Reason("nativity-axis-tag-empty"));
        if (string.IsNullOrWhiteSpace(embodimentId) || !AllowedEmbodiments.Contains(embodimentId))
            throw new InvalidOperationException(Reason($"embodiment-not-allowed|id={embodimentId}"));
        ArgumentNullException.ThrowIfNull(verseText);

        string trimmed = verseText.Trim();
        if (trimmed.Length < VoiceVerseReceipt.MinVerseTextLength || trimmed.Length > VoiceVerseReceipt.MaxVerseTextLength)
            throw new InvalidOperationException(Reason(
                $"verse-text-length-out-of-range|len={trimmed.Length.ToString(CultureInfo.InvariantCulture)}"));

        if (!(durationSeconds >= VoiceVerseReceipt.MinSeconds && durationSeconds <= VoiceVerseReceipt.MaxSeconds))
            throw new InvalidOperationException(Reason(
                $"duration-out-of-range|seconds={durationSeconds.ToString("F3", CultureInfo.InvariantCulture)}"));
        if (sampleRate != VoiceVerseReceipt.CinemaSampleRate)
            throw new InvalidOperationException(Reason(
                $"sample-rate-not-cinema|rate={sampleRate.ToString(CultureInfo.InvariantCulture)}|required={VoiceVerseReceipt.CinemaSampleRate}"));

        // Tokenise into Unicode letters - mirrors PhonemeAligner.
        var labels = new List<string>(trimmed.Length);
        foreach (char c in trimmed)
        {
            if (char.IsLetter(c))
                labels.Add(char.ToUpperInvariant(c).ToString());
        }
        if (labels.Count == 0)
            throw new InvalidOperationException(Reason("verse-text-has-no-letters"));

        int phonemeCount = labels.Count;
        int sampleCount = (int)Math.Round(durationSeconds * sampleRate);
        if (sampleCount < phonemeCount)
            throw new InvalidOperationException(Reason(
                $"sample-count-below-phoneme-count|samples={sampleCount}|phonemes={phonemeCount}"));

        int samplesPerSlot = sampleCount / phonemeCount;
        var pcm = new byte[sampleCount * 2];

        // Render each phoneme slot.
        for (int p = 0; p < phonemeCount; p++)
        {
            string letter = labels[p];
            var (f0, f1, f2) = DeriveFormants(nativityAxisTag, embodimentId, letter);

            int slotStart = p * samplesPerSlot;
            int slotEnd = (p == phonemeCount - 1) ? sampleCount : slotStart + samplesPerSlot;
            int slotLen = slotEnd - slotStart;

            for (int i = 0; i < slotLen; i++)
            {
                int globalIdx = slotStart + i;
                double t = i / (double)sampleRate;
                double windowPos = (i + 0.5) / slotLen;
                double hann = 0.5 - 0.5 * Math.Cos(2.0 * Math.PI * windowPos);
                double s = 0.5 * Math.Sin(2.0 * Math.PI * f0 * t)
                         + 0.3 * Math.Sin(2.0 * Math.PI * f1 * t)
                         + 0.2 * Math.Sin(2.0 * Math.PI * f2 * t);
                s *= hann;
                if (s > 1.0) s = 1.0;
                if (s < -1.0) s = -1.0;
                short v = (short)Math.Round(s * 32767.0);
                int offset = globalIdx * 2;
                pcm[offset] = (byte)(v & 0xFF);
                pcm[offset + 1] = (byte)((v >> 8) & 0xFF);
            }
        }

        // Phoneme onsets spread strictly inside (0, durMs).
        double durMs = durationSeconds * 1000.0;
        var phonemes = new PhonemeOnset[phonemeCount];
        var trackSb = new StringBuilder();
        for (int i = 0; i < phonemeCount; i++)
        {
            double t = (i + 0.5) * durMs / phonemeCount;
            phonemes[i] = new PhonemeOnset(t, labels[i]);
            if (i > 0) trackSb.Append('|');
            trackSb.Append(labels[i]).Append('@').Append(t.ToString("F3", CultureInfo.InvariantCulture));
        }
        string trackHashHex = Convert.ToHexString(
            Blake2bHash.Hash(Encoding.UTF8.GetBytes(trackSb.ToString()), 32).Digest);
        string textHashHex = Convert.ToHexString(
            Blake2bHash.Hash(Encoding.UTF8.GetBytes(trimmed), 32).Digest);
        string pcmHashHex = Convert.ToHexString(Blake2bHash.Hash(pcm, 32).Digest);

        byte[] wavBytes = WrapRiffPcm16Mono(pcm, sampleRate);
        string wavHashHex = Convert.ToHexString(Blake2bHash.Hash(wavBytes, 32).Digest);

        var receipt = new VoiceVerseReceipt(
            Schema: VoiceVerseReceipt.SchemaTag,
            BeatId: beatId,
            StoryAxisTag: storyAxisTag,
            NativityAxisTag: nativityAxisTag,
            EmbodimentId: embodimentId,
            BackendKind: VoiceVerseReceipt.BackendDeterministicFormantStub,
            DurationSeconds: durationSeconds,
            SampleRate: sampleRate,
            ChannelCount: VoiceVerseReceipt.RequiredChannelCount,
            BitDepth: VoiceVerseReceipt.RequiredBitDepth,
            SampleCount: sampleCount,
            VerseText: trimmed,
            VerseTextHashBlake2b: textHashHex,
            PhonemeCount: phonemeCount,
            Phonemes: phonemes,
            PhonemeTrackHashBlake2b: trackHashHex,
            VoicePcmHashBlake2b: pcmHashHex,
            VoiceWavBytesHashBlake2b: wavHashHex,
            VoiceVerseHashBlake2b: "",
            Reason: Reason($"synth|phonemes={phonemeCount}|samples={sampleCount}|sr={sampleRate}"),
            SignatureHex: "");

        return (receipt, wavBytes);
    }

    private static (double F0, double F1, double F2) DeriveFormants(
        string nativityAxisTag, string embodimentId, string letter)
    {
        string keyStr = $"cinema.voice.verse|{nativityAxisTag}|{embodimentId}|{letter}";
        var seed = Blake2bHash.Hash(Encoding.UTF8.GetBytes(keyStr), 32).Digest;
        uint s0 = ((uint)seed[0]) | ((uint)seed[1] << 8) | ((uint)seed[2] << 16) | ((uint)seed[3] << 24);
        uint s1 = ((uint)seed[4]) | ((uint)seed[5] << 8) | ((uint)seed[6] << 16) | ((uint)seed[7] << 24);
        uint s2 = ((uint)seed[8]) | ((uint)seed[9] << 8) | ((uint)seed[10] << 16) | ((uint)seed[11] << 24);
        double f0 = 120.0 + (s0 % 121u);    // [120, 240]
        double f1 = 300.0 + (s1 % 701u);    // [300, 1000]
        double f2 = 800.0 + (s2 % 1701u);   // [800, 2500]
        return (f0, f1, f2);
    }

    /// <summary>
    /// Live writer gated on <see cref="GateEnvVar"/> (RUN_REAL_TTS).
    /// Charter never sets this gate. Throws "live-tts-gate-off"
    /// when the gate is closed (NEVER silent stub fallback).
    /// </summary>
    public static VoiceVerseReceipt Render(
        string beatId,
        string storyAxisTag,
        string nativityAxisTag,
        string embodimentId,
        string verseText,
        double durationSeconds,
        string outDir,
        int sampleRate = VoiceVerseReceipt.CinemaSampleRate)
    {
        ArgumentNullException.ThrowIfNull(outDir);
        if (!IsLiveTtsEnabled())
            throw new InvalidOperationException(Reason("live-tts-gate-off|set RUN_REAL_TTS=1 to enable"));

        var (receipt, wavBytes) = Mix(beatId, storyAxisTag, nativityAxisTag,
            embodimentId, verseText, durationSeconds, sampleRate);
        Directory.CreateDirectory(outDir);
        File.WriteAllBytes(Path.Combine(outDir, DefaultVoiceFileName), wavBytes);
        return receipt;
    }

    public static bool IsLiveTtsEnabled() =>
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

    private static byte[] CanonicalJson(VoiceVerseReceipt r)
    {
        var stripped = r with { VoiceVerseHashBlake2b = "", SignatureHex = "" };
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

    public static VoiceVerseReceipt Sign(VoiceVerseReceipt r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            VoiceVerseHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(VoiceVerseReceipt r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.VoiceVerseHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex)) return false;
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.VoiceVerseHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expected = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
