// Bharat Cinema OS · E7.M4 — Adaptive mixer.
//
// Deterministic procedural mixer. Given a set of StemBuffers and a
// SIGNED MixPolicy, emits a single 16-bit PCM mono MixedBuffer.
// No EQ, no compression, no reverb — linear sum with per-stem +
// master gain, clamped to int16.
//
// Refuses unsigned/tampered policy.
// Refuses mismatched sample rates or sample counts across buffers.
// Refuses buffers whose stem tag has no gain entry in the policy.

using System;
using System.Collections.Immutable;
using System.Numerics;
using SharedLibrary.Intelligence.Music.V1.Stem;

namespace SharedLibrary.Intelligence.Music.V1.Mix;

public static class AdaptiveMixer
{
    public const string Ns = "cinema.music.real.mix";

    public static MixedBuffer Mix(
        ImmutableArray<StemBuffer> buffers,
        MixPolicy signedPolicy,
        BigInteger verifyExp,
        BigInteger verifyModulus)
    {
        if (buffers.IsDefault) throw new ArgumentNullException(nameof(buffers));
        ArgumentNullException.ThrowIfNull(signedPolicy);
        if (buffers.Length == 0)
            throw new InvalidOperationException($"{Ns}|no-buffers");
        if (string.IsNullOrEmpty(signedPolicy.SignatureHex))
            throw new InvalidOperationException($"{Ns}|refuse-unsigned-policy");
        if (!MixPolicySigner.Verify(signedPolicy, verifyExp, verifyModulus))
            throw new InvalidOperationException($"{Ns}|refuse-tampered-policy");

        int rate = buffers[0].SampleRateHz;
        int len = buffers[0].Samples16.Length;
        foreach (var b in buffers)
        {
            ArgumentNullException.ThrowIfNull(b);
            if (b.SampleRateHz != rate)
                throw new InvalidOperationException($"{Ns}|mismatched-sample-rate|{b.StemTag}");
            if (b.Samples16.Length != len)
                throw new InvalidOperationException($"{Ns}|mismatched-length|{b.StemTag}");
        }

        // Build gain lookup once.
        var gainLut = new System.Collections.Generic.Dictionary<string, double>(StringComparer.Ordinal);
        foreach (var g in signedPolicy.StemGains)
        {
            gainLut[g.StemTag] = DbToLinear(g.GainDb);
        }
        double master = DbToLinear(signedPolicy.MasterGainDb);

        // Resolve per-buffer gain.
        double[] perBuffer = new double[buffers.Length];
        for (int i = 0; i < buffers.Length; i++)
        {
            if (!gainLut.TryGetValue(buffers[i].StemTag, out double g))
                throw new InvalidOperationException($"{Ns}|missing-gain|{buffers[i].StemTag}");
            perBuffer[i] = g;
        }

        short[] outSamples = new short[len];
        for (int i = 0; i < len; i++)
        {
            double acc = 0.0;
            for (int s = 0; s < buffers.Length; s++)
            {
                double sample = buffers[s].Samples16[i] / 32768.0;
                acc += sample * perBuffer[s];
            }
            acc *= master;
            if (acc > 1.0) acc = 1.0; else if (acc < -1.0) acc = -1.0;
            outSamples[i] = (short)Math.Round(acc * 32767.0);
        }

        return new MixedBuffer(rate, 1, ImmutableArray.Create(outSamples));
    }

    public static double DbToLinear(double db) => Math.Pow(10.0, db / 20.0);

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
