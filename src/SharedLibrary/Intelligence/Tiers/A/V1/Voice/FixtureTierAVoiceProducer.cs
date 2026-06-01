// Bharat Cinema OS · E1.T4 — Deterministic fixture voice producer.
//
// Emits exactly 1 second of mono int16 PCM at the request sample
// rate. Each sample is generated via splitmix64 keyed by
// (requestHash, sampleIndex) and mapped to int16 range
// [-12000, +12000] (no clipping). This is a fixture: the actual
// production pipeline uses a live Indic TTS adapter, gated behind
// RUN_TIER_A_REAL_LIVE=1 and deferred to a separate ticket.

using System;
using System.Collections.Immutable;
using System.Numerics;
using System.Text;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Tiers.A.V1.Voice;

public sealed class FixtureTierAVoiceProducer : ITierAVoiceProducer
{
    public const string Ns = "cinema.tier.a.real.voice.producer";
    private const int FixtureDurationSeconds = 1;

    public TierAVoiceProduction Produce(
        TierAVoiceRequest signedRequest,
        BigInteger d,
        BigInteger e,
        BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(signedRequest);
        if (!TierAVoiceRequestSigner.Verify(signedRequest, e, n))
            throw new InvalidOperationException(Reason("request-unsigned"));

        int rate = signedRequest.SampleRateHz;
        int sampleCount = rate * FixtureDurationSeconds;

        // Seed: hash of "fixture-voice:" + requestHash as 64 bits.
        var seedBytes = Blake2bHash.Hash(Encoding.UTF8.GetBytes("fixture-voice:" + signedRequest.RequestHashBlake2b), 8).Digest;
        ulong state = BitConverter.ToUInt64(seedBytes, 0);

        var samples = new short[sampleCount];
        for (int i = 0; i < sampleCount; i++)
        {
            state = unchecked(state + 0x9E3779B97F4A7C15UL);
            ulong z = state;
            z = unchecked((z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL);
            z = unchecked((z ^ (z >> 27)) * 0x94D049BB133111EBUL);
            z = z ^ (z >> 31);
            // Map low 16 bits → [-12000, +12000].
            int raw = (int)(z & 0xFFFFUL); // 0..65535
            int mapped = ((raw * 24000) / 65535) - 12000;
            samples[i] = (short)mapped;
        }

        var samplesIm = ImmutableArray.Create(samples);
        var signedReceipt = TierAVoiceReceiptSigner.Sign(
            TierAVoiceReceiptSigner.Assemble(signedRequest, samplesIm, e, n),
            d, e, n);

        return new TierAVoiceProduction(signedReceipt, samplesIm);
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
