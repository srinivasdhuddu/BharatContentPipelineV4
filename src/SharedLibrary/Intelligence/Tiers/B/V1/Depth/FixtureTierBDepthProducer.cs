// Bharat Cinema OS Â· E2.B3 â€” Fixture Tier B depth producer.
//
// NOT real MiDaS. Deterministic fixture producer that emits
// WidthPx*HeightPx*2 bytes built by concatenated Blake2b-256 of
// "fixture-depth:"+requestHashHex+":"+i, then signs the receipt.

using System;
using System.Collections.Immutable;
using System.Numerics;
using System.Text;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Tiers.B.V1.Depth;

public sealed class FixtureTierBDepthProducer : ITierBDepthProducer
{
    public const string Ns = "cinema.tier.b.real.depth.producer";

    public TierBDepthProduction Produce(
        TierBDepthRequest signedRequest,
        BigInteger d,
        BigInteger e,
        BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(signedRequest);
        if (!TierBDepthRequestSigner.Verify(signedRequest, e, n))
            throw new InvalidOperationException(Reason("request-unsigned"));

        int total = signedRequest.WidthPx * signedRequest.HeightPx * 2;
        var bytes = new byte[total];
        int written = 0;
        int i = 0;
        while (written < total)
        {
            var block = Blake2bHash.Hash(
                Encoding.UTF8.GetBytes($"fixture-depth:{signedRequest.RequestHashBlake2b}:{i}"),
                32).Digest;
            int copy = Math.Min(block.Length, total - written);
            Buffer.BlockCopy(block, 0, bytes, written, copy);
            written += copy;
            i++;
        }

        var receipt = TierBDepthReceiptSigner.Sign(
            TierBDepthReceiptSigner.Assemble(signedRequest, bytes, e, n), d, e, n);

        return new TierBDepthProduction(receipt, ImmutableArray.Create(bytes));
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
