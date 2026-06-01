// Bharat Cinema OS · E5.H3 — Fixture Tier-E frame producer.
//
// NOT real Blender Cycles. Deterministic fixture producer that
// emits a 32-byte Blake2b-256 digest of
// "fixture-tier-e-frame:"+requestHashHex+":"+frameIndex,
// then signs the per-frame receipt. Live Cycles deferred behind
// RUN_TIER_E_REAL_LIVE=1.

using System;
using System.Collections.Immutable;
using System.Numerics;
using System.Text;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Tiers.E.V1.Scene;

public sealed class FixtureTierEFrameProducer : ITierEFrameProducer
{
    public const string Ns = "cinema.tier.e.real.frame.producer";

    public TierEFrameProduction Produce(
        TierESceneRequest signedRequest,
        int frameIndex,
        BigInteger d,
        BigInteger e,
        BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(signedRequest);
        if (!TierESceneRequestSigner.Verify(signedRequest, e, n))
            throw new InvalidOperationException(Reason("request-unsigned"));
        if (frameIndex < 0 || frameIndex >= signedRequest.FrameCount)
            throw new InvalidOperationException(Reason("frame-index-out-of-range"));

        var bytes = Blake2bHash.Hash(
            Encoding.UTF8.GetBytes($"fixture-tier-e-frame:{signedRequest.RequestHashBlake2b}:{frameIndex}"),
            32).Digest;

        var receipt = TierEFrameReceiptSigner.Sign(
            TierEFrameReceiptSigner.Assemble(signedRequest, frameIndex, bytes, e, n),
            d, e, n);

        return new TierEFrameProduction(receipt, ImmutableArray.Create(bytes));
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
