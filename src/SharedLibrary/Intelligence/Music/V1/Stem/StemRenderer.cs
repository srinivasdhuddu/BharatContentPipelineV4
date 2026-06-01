// Bharat Cinema OS · E7.M3 — Procedural stem renderer.
//
// Deterministic, owned-IP, no third-party DSP. Given a signed
// MotifArrangement, render four canonical 16-bit PCM mono stems:
//   lead → sine                 (220 Hz · 2^(deg/12))
//   pad  → sine + 1/2 sine at 2x (gentle dyad)
//   perc → square gated by short decay envelope
//   bass → triangle, one octave down
//
// All maths are pure float64; the same inputs yield byte-equal samples.
//
// Refuses unsigned or tampered arrangement (verified via
// MotifArrangementSigner). Refuses unknown stem tags.

using System;
using System.Collections.Immutable;
using System.Numerics;
using SharedLibrary.Intelligence.Music.V1.Orchestrator;

namespace SharedLibrary.Intelligence.Music.V1.Stem;

public static class StemRenderer
{
    public const string Ns = "cinema.music.real.stem";

    public const double BaseFrequencyHz = 220.0;

    public static ImmutableArray<StemBuffer> Render(
        MotifArrangement arrangement,
        BigInteger verifyExp,
        BigInteger verifyModulus,
        int sampleRateHz = 22050)
    {
        ArgumentNullException.ThrowIfNull(arrangement);
        if (string.IsNullOrEmpty(arrangement.SignatureHex))
            throw new InvalidOperationException($"{Ns}|refuse-unsigned-arrangement");
        if (!MotifArrangementSigner.Verify(arrangement, verifyExp, verifyModulus))
            throw new InvalidOperationException($"{Ns}|refuse-tampered-arrangement|motifId={arrangement.MotifId}");
        if (sampleRateHz <= 0)
            throw new ArgumentOutOfRangeException(nameof(sampleRateHz), $"{Ns}|sample-rate-non-positive");
        if (arrangement.NoteEvents.IsDefault || arrangement.NoteEvents.Length == 0)
            throw new InvalidOperationException($"{Ns}|arrangement-empty");

        // total duration in samples from last note's end
        long maxTick = 0;
        foreach (var n in arrangement.NoteEvents)
        {
            long end = n.StartTickQuarter + n.DurationTicks;
            if (end > maxTick) maxTick = end;
        }
        double secondsPerTick = 60.0 / (arrangement.TempoBpm * (double)MotifArrangement.PulsesPerQuarter);
        int totalSamples = (int)Math.Ceiling(maxTick * secondsPerTick * sampleRateHz);
        if (totalSamples <= 0)
            throw new InvalidOperationException($"{Ns}|computed-zero-length");

        string[] stems = new[]
        {
            MotifArrangement.StemLead,
            MotifArrangement.StemPad,
            MotifArrangement.StemPerc,
            MotifArrangement.StemBass,
        };

        var buffers = ImmutableArray.CreateBuilder<StemBuffer>(stems.Length);
        foreach (var stem in stems)
        {
            double[] mix = new double[totalSamples];
            foreach (var note in arrangement.NoteEvents)
            {
                if (!string.Equals(note.StemTag, stem, StringComparison.Ordinal)) continue;
                if (!IsKnownStem(note.StemTag))
                    throw new InvalidOperationException($"{Ns}|unknown-stem|{note.StemTag}");

                int startSample = (int)Math.Round(note.StartTickQuarter * secondsPerTick * sampleRateHz);
                int durSamples = (int)Math.Round(note.DurationTicks * secondsPerTick * sampleRateHz);
                if (durSamples <= 0) continue;

                double freq = BaseFrequencyHz * Math.Pow(2.0, note.ScaleDegreeIndex / 12.0);
                double phaseInc = 2.0 * Math.PI * freq / sampleRateHz;
                double amp = note.VelocityFraction * 0.6;

                for (int i = 0; i < durSamples; i++)
                {
                    int idx = startSample + i;
                    if (idx < 0 || idx >= totalSamples) continue;
                    double t = i;
                    double phase = phaseInc * t;
                    double env = EnvelopeLinearAdsr(i, durSamples);
                    double s = stem switch
                    {
                        var x when x == MotifArrangement.StemLead => Math.Sin(phase),
                        var x when x == MotifArrangement.StemPad => 0.7 * Math.Sin(phase) + 0.3 * Math.Sin(phase * 2.0),
                        var x when x == MotifArrangement.StemPerc => Square(phase) * Math.Max(0.0, 1.0 - (double)i / durSamples),
                        var x when x == MotifArrangement.StemBass => Triangle(phase * 0.5),
                        _ => 0.0,
                    };
                    mix[idx] += s * env * amp;
                }
            }

            short[] samples = new short[totalSamples];
            for (int i = 0; i < totalSamples; i++)
            {
                double v = mix[i];
                if (v > 1.0) v = 1.0; else if (v < -1.0) v = -1.0;
                samples[i] = (short)Math.Round(v * 32767.0);
            }
            buffers.Add(new StemBuffer(
                StemTag: stem,
                SampleRateHz: sampleRateHz,
                Channels: 1,
                Samples16: ImmutableArray.Create(samples)));
        }

        return buffers.ToImmutable();
    }

    private static bool IsKnownStem(string s) =>
        s == MotifArrangement.StemLead ||
        s == MotifArrangement.StemPad ||
        s == MotifArrangement.StemPerc ||
        s == MotifArrangement.StemBass;

    private static double EnvelopeLinearAdsr(int i, int total)
    {
        // attack 5% / sustain 75% / release 20%
        double attack = total * 0.05;
        double release = total * 0.20;
        if (i < attack) return i / attack;
        double releaseStart = total - release;
        if (i >= releaseStart) return Math.Max(0.0, 1.0 - (i - releaseStart) / release);
        return 1.0;
    }

    private static double Square(double phase)
    {
        double m = phase % (2.0 * Math.PI);
        if (m < 0) m += 2.0 * Math.PI;
        return m < Math.PI ? 1.0 : -1.0;
    }

    private static double Triangle(double phase)
    {
        double m = phase % (2.0 * Math.PI);
        if (m < 0) m += 2.0 * Math.PI;
        double t = m / (2.0 * Math.PI); // 0..1
        return t < 0.5 ? (4.0 * t - 1.0) : (3.0 - 4.0 * t);
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
