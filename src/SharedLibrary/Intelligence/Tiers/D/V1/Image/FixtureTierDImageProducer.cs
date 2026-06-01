// Bharat Cinema OS · E4.D3 — Fixture Tier-D image producer.
//
// NOT real ComfyUI/SDXL. Deterministic fixture producer that
// emits a 32-byte Blake2b-256 digest of
// "fixture-tier-d-image:" + requestHashHex, then signs the
// image receipt.

using System;
using System.Collections.Immutable;
using System.Numerics;
using System.Text;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Tiers.D.V1.Image;

public sealed class FixtureTierDImageProducer : ITierDImageProducer
{
    public const string Ns = "cinema.tier.d.real.image.producer";

    public TierDImageProduction Produce(
        TierDImageRequest signedRequest,
        BigInteger d,
        BigInteger e,
        BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(signedRequest);
        if (!TierDImageRequestSigner.Verify(signedRequest, e, n))
            throw new InvalidOperationException(Reason("request-unsigned"));

        var bytes = Blake2bHash.Hash(
            Encoding.UTF8.GetBytes($"fixture-tier-d-image:{signedRequest.RequestHashBlake2b}"),
            32).Digest;

        var receipt = TierDImageReceiptSigner.Sign(
            TierDImageReceiptSigner.Assemble(signedRequest, bytes, e, n),
            d, e, n);

        return new TierDImageProduction(receipt, ImmutableArray.Create(bytes));
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
