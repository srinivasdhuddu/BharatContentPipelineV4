// Bharat Cinema OS Â· E3.C3 â€” Fixture Tier C frame producer.
//
// NOT real Blender EEVEE. Deterministic fixture producer that
// emits a 32-byte Blake2b-256 digest of
// "fixture-tier c-frame:"+requestHashHex+":"+frameIndex,
// then signs the per-frame receipt.

using System;
using System.Collections.Immutable;
using System.Numerics;
using System.Text;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Tiers.C.V1.Scene;

public sealed class FixtureTierCFrameProducer : ITierCFrameProducer
{
    public const string Ns = "cinema.tier.c.real.frame.producer";

    public TierCFrameProduction Produce(
        TierCSceneRequest signedRequest,
        int frameIndex,
        BigInteger d,
        BigInteger e,
        BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(signedRequest);
        if (!TierCSceneRequestSigner.Verify(signedRequest, e, n))
            throw new InvalidOperationException(Reason("request-unsigned"));
        if (frameIndex < 0 || frameIndex >= signedRequest.FrameCount)
            throw new InvalidOperationException(Reason("frame-index-out-of-range"));

        var bytes = Blake2bHash.Hash(
            Encoding.UTF8.GetBytes($"fixture-tier c-frame:{signedRequest.RequestHashBlake2b}:{frameIndex}"),
            32).Digest;

        var receipt = TierCFrameReceiptSigner.Sign(
            TierCFrameReceiptSigner.Assemble(signedRequest, frameIndex, bytes, e, n),
            d, e, n);

        return new TierCFrameProduction(receipt, ImmutableArray.Create(bytes));
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
