// Phase A3 — Deterministic placeholder waveform.
//
// When Piper is unavailable on the host, we still need a byte-deterministic
// PCM payload so the pipeline produces a signed SpeechClip. We synthesise
// 16-bit mono PCM at 22050 Hz from a seed-driven xorshift64 stream
// shaped by a slow envelope so the result is plausible-ish (and so the
// LipSync envelope extractor produces something non-trivial).
//
// Ns: cinema.rcos.runtime.tts.placeholder

using System;
using System.Text;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Runtime.Tts.V1;

public static class DeterministicPlaceholderWaveform
{
    public const string Ns = "cinema.rcos.runtime.tts.placeholder";
    public const int DefaultSampleRateHz = 22050;

    /// <summary>
    /// Produces little-endian 16-bit mono PCM (no WAV header).
    /// Sample count derived from text length so identical text yields
    /// identical duration.
    /// </summary>
    public static byte[] Build(string text, string voiceName, string jobId,
                                int sampleRateHz = DefaultSampleRateHz)
    {
        if (string.IsNullOrEmpty(text)) text = " ";
        if (sampleRateHz <= 0) throw new ArgumentOutOfRangeException(nameof(sampleRateHz));

        // ~80 ms per character, clamped to 0.4..30 s.
        int millis = Math.Clamp(text.Length * 80, 400, 30_000);
        int sampleCount = (int)((long)sampleRateHz * millis / 1000L);

        // Seed = Blake2b(ns + voice + text + jobId), folded into 64 bits.
        var seedBytes = Blake2bHash.Hash(
            Encoding.UTF8.GetBytes($"{Ns}:{voiceName}|{text}|{jobId}|{sampleRateHz}"), 32).Digest;
        ulong state = BitConverter.ToUInt64(seedBytes, 0);
        if (state == 0) state = 0x9E3779B97F4A7C15UL;

        var pcm = new byte[sampleCount * 2];
        // Slow amplitude envelope (in thousandths, no float): triangular over duration.
        for (int i = 0; i < sampleCount; i++)
        {
            // xorshift64
            state ^= state << 13;
            state ^= state >> 7;
            state ^= state << 17;
            // 16-bit signed centred sample
            short noise = (short)((int)(state & 0xFFFF) - 32768);

            // Triangular envelope 0..1000..0
            int phase = (int)((long)i * 2000L / Math.Max(1, sampleCount));
            int amp1000 = phase <= 1000 ? phase : 2000 - phase;
            int shaped = (int)(((long)noise * amp1000) / 1000);
            short s = (short)Math.Clamp(shaped, short.MinValue, short.MaxValue);
            pcm[i * 2]     = (byte)(s & 0xFF);
            pcm[i * 2 + 1] = (byte)((s >> 8) & 0xFF);
        }
        return pcm;
    }
}
