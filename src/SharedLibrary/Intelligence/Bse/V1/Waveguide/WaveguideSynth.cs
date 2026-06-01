// Bharat Cinema OS · N7 sub-step N7.6 · WaveguideSynth.
//
// Deterministic physical synthesis. v0 ships ONE kernel — the
// Karplus–Strong plucked-string (`bse-sitar-v0`). Other 5
// catalogue tags refuse Render until their kernels ship.
//
// Determinism contract (Charter Rule 4):
//   - Excitation burst derived from Blake2b(scoreHash || paramsHash
//     || seed-be || event-index-be) — no Random, no DateTime.Now.
//   - Each sample rounded to 1e-6 after every multiply-add via
//     Math.Round(..., 6, MidpointRounding.ToEven). This is what
//     neutralises SSE/AVX rounding differences across machines.
//   - PCM hash computed over canonical int32 little-endian
//     (sample × 1e6) bytes — locale-free, endian-pinned.

using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Text;
using SharedLibrary.Intelligence.Bse.V1.Conductor;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Bse.V1.Waveguide;

public static class WaveguideSynth
{
    public const string Ns = "cinema.bse.waveguide";

    /// <summary>
    /// Renders the score through the chosen instrument kernel and
    /// returns an unsigned <see cref="PcmBundle"/>. Caller must Sign.
    /// </summary>
    public static PcmBundle Render(
        BseScoreBundle  score,
        WaveguideParams parameters,
        string          sceneNodeId,
        long            seed)
    {
        ArgumentNullException.ThrowIfNull(score);
        ArgumentNullException.ThrowIfNull(parameters);
        if (string.IsNullOrEmpty(score.BundleHashBlake2b))
            throw new InvalidOperationException(Reason("score-unsigned"));
        if (string.IsNullOrEmpty(parameters.ParamsHashBlake2b))
            throw new InvalidOperationException(Reason("params-unsigned"));
        if (string.IsNullOrWhiteSpace(sceneNodeId))
            throw new InvalidOperationException(Reason("scene-node-id-empty"));
        if (!WaveguideInstrumentTag.IsImplemented(parameters.InstrumentTag))
            throw new InvalidOperationException(Reason("instrument-not-implemented"));

        if (!BseScoreBundleSigner.TryParseEvents(score.ScoreEventsCanonicalCsv, out var events))
            throw new InvalidOperationException(Reason("score-events-malformed"));
        if (events.Count == 0)
            throw new InvalidOperationException(Reason("score-events-empty"));

        var sampleRate = parameters.SampleRate;

        // Total sample count = ceil(maxEndTickMilli * sampleRate / 1000).
        var maxEndTickMilli = 0;
        for (var i = 0; i < events.Count; i++)
        {
            var end = events[i].StartTickMilli + events[i].DurationMilli;
            if (end > maxEndTickMilli) maxEndTickMilli = end;
        }
        var sampleCount = (int)(((long)maxEndTickMilli * sampleRate + 999) / 1000);
        if (sampleCount <= 0)
            throw new InvalidOperationException(Reason("sample-count-non-positive"));

        var mix = new double[sampleCount];

        // Per-event Karplus–Strong synthesis (sitar v0).
        for (var idx = 0; idx < events.Count; idx++)
            RenderKarplusStrongEvent(
                events[idx], idx, sampleRate, score.BundleHashBlake2b,
                parameters.ParamsHashBlake2b, seed, mix);

        // Canonicalise to int32 little-endian (sample × 1e6).
        var pcmBytes = new byte[sampleCount * sizeof(int)];
        for (var i = 0; i < sampleCount; i++)
        {
            var clamped = mix[i];
            if (clamped > 1.0) clamped = 1.0;
            if (clamped < -1.0) clamped = -1.0;
            var q = (int)Math.Round(clamped * 1_000_000.0, MidpointRounding.ToEven);
            BinaryPrimitives.WriteInt32LittleEndian(pcmBytes.AsSpan(i * sizeof(int), sizeof(int)), q);
        }
        var pcmHash = Convert.ToHexString(Blake2bHash.Hash(pcmBytes, 32).Digest);

        return PcmBundleSigner.Assemble(
            sceneNodeId:       sceneNodeId,
            scoreHashBlake2b:  score.BundleHashBlake2b,
            paramsHashBlake2b: parameters.ParamsHashBlake2b,
            instrumentTag:     parameters.InstrumentTag,
            sampleRate:        sampleRate,
            channelCount:      parameters.ChannelCount,
            sampleCount:       sampleCount,
            seed:              seed,
            pcmHashBlake2b:    pcmHash);
    }

    private static void RenderKarplusStrongEvent(
        BseScoreEvent ev, int eventIdx, int sampleRate,
        string scoreHash, string paramsHash, long seed, double[] mix)
    {
        // semitone -> frequency (A4 = 69 = 440 Hz).
        var freq = 440.0 * Math.Pow(2.0, (ev.Semitone - 69) / 12.0);
        if (freq <= 0) return;
        var L = (int)Math.Max(2, Math.Round(sampleRate / freq));

        // Excitation burst from Blake2b digest of all stable keys.
        var seedBytes = new byte[8];
        BinaryPrimitives.WriteInt64BigEndian(seedBytes, seed);
        var idxBytes  = new byte[4];
        BinaryPrimitives.WriteInt32BigEndian(idxBytes, eventIdx);
        var mixInput = new List<byte>(scoreHash.Length + paramsHash.Length + 14);
        mixInput.AddRange(Encoding.ASCII.GetBytes(scoreHash));
        mixInput.Add(0x00);
        mixInput.AddRange(Encoding.ASCII.GetBytes(paramsHash));
        mixInput.Add(0x00);
        mixInput.AddRange(seedBytes);
        mixInput.AddRange(idxBytes);
        var digest = Blake2bHash.Hash(mixInput.ToArray(), 32).Digest;

        var buf = new double[L];
        for (var i = 0; i < L; i++)
        {
            // Map each byte to [-1, +1] via (b/127.5 - 1), rounded to 1e-6.
            buf[i] = Math.Round((digest[i % digest.Length] / 127.5) - 1.0, 6, MidpointRounding.ToEven);
        }

        var startSample = (int)(((long)ev.StartTickMilli * sampleRate) / 1000);
        var durSamples  = (int)(((long)ev.DurationMilli  * sampleRate) / 1000);
        var endSample   = Math.Min(mix.Length, startSample + durSamples);

        // K-S recurrence with simple two-tap lowpass + slight amplitude envelope.
        for (var n = 0; n < endSample - startSample; n++)
        {
            var ringIdx = n % L;
            var prev1   = buf[ringIdx];
            var prev2   = buf[(ringIdx + L - 1) % L];
            var next    = Math.Round(0.5 * (prev1 + prev2), 6, MidpointRounding.ToEven);
            buf[ringIdx] = next;

            // Linear amplitude decay from 1.0 to 0.0 across the event.
            var env = Math.Round(1.0 - ((double)n / Math.Max(1, endSample - startSample)), 6, MidpointRounding.ToEven);
            var sample = Math.Round(next * env * 0.5, 6, MidpointRounding.ToEven);
            mix[startSample + n] = Math.Round(mix[startSample + n] + sample, 6, MidpointRounding.ToEven);
        }
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
