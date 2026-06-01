// Phase A3 — Per-frame envelope extractor for SpeechClip → LipSync.
//
// Converts little-endian 16-bit mono PCM into an int-thousandths
// envelope at the target frame rate (default 24 fps). Each frame's
// value is the mean absolute amplitude across its sample window,
// scaled to [0..1000]. No float in the output.
//
// Determinism contract: pure integer math, exact integer division.
//
// Ns: cinema.rcos.runtime.tts.envelope

using System;
using System.Collections.Immutable;

namespace SharedLibrary.Intelligence.Runtime.Tts.V1;

public static class EnvelopeExtractor
{
    public const string Ns = "cinema.rcos.runtime.tts.envelope";

    public static ImmutableArray<int> Extract(
        byte[] pcm16LeMono, int sampleRateHz, int framesPerSecond)
    {
        if (pcm16LeMono is null) throw new ArgumentNullException(nameof(pcm16LeMono));
        if (sampleRateHz <= 0) throw new ArgumentOutOfRangeException(nameof(sampleRateHz));
        if (framesPerSecond <= 0) throw new ArgumentOutOfRangeException(nameof(framesPerSecond));
        if (pcm16LeMono.Length % 2 != 0)
            throw new ArgumentException($"{Ns}|pcm-bytes-not-even", nameof(pcm16LeMono));

        int sampleCount = pcm16LeMono.Length / 2;
        int samplesPerFrame = Math.Max(1, sampleRateHz / framesPerSecond);
        int frameCount = (sampleCount + samplesPerFrame - 1) / samplesPerFrame;
        if (frameCount == 0) return ImmutableArray<int>.Empty;

        var builder = ImmutableArray.CreateBuilder<int>(frameCount);
        for (int f = 0; f < frameCount; f++)
        {
            int start = f * samplesPerFrame;
            int end = Math.Min(start + samplesPerFrame, sampleCount);
            long acc = 0;
            int n = end - start;
            for (int i = start; i < end; i++)
            {
                int lo = pcm16LeMono[i * 2];
                int hi = (sbyte)pcm16LeMono[i * 2 + 1];
                int s = (hi << 8) | lo;
                acc += s < 0 ? -s : s;
            }
            int meanAbs = n == 0 ? 0 : (int)(acc / n); // 0..32768
            int thou = Math.Clamp((int)((long)meanAbs * 1000L / 32768L), 0, 1000);
            builder.Add(thou);
        }
        return builder.MoveToImmutable();
    }

    public static int CountFrames(int sampleCount, int sampleRateHz, int framesPerSecond)
    {
        if (sampleRateHz <= 0 || framesPerSecond <= 0) return 0;
        int samplesPerFrame = Math.Max(1, sampleRateHz / framesPerSecond);
        return (sampleCount + samplesPerFrame - 1) / samplesPerFrame;
    }
}
