// Bharat Cinema OS Â· E1.T3 â€” Deterministic fixture frame producer.
//
// Pure-deterministic fixture bytes derived from the signed request
// hash (Blake2b-256 over "fixture-frame:" + requestHash + ":" + i,
// concatenated for i in [0..64)). ~2 KiB per fixture. Mime is
// honest-tagged "image/png" but NO real PNG header is present â€”
// fixture only, never to ship as a Tier A frame on the actual
// pipeline. The live adapter (T3-Live, deferred) produces real
// gpt-image-1.5 bytes.

using System;
using System.Collections.Immutable;
using System.IO;
using System.Numerics;
using System.Text;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Tiers.A.V1.Frame;

public sealed class FixtureTierAFrameProducer : ITierAFrameProducer
{
    public const string Ns = "cinema.tier.a.real.frame.producer";

    public TierAFrameProduction Produce(
        TierAFrameRequest signedRequest,
        BigInteger d,
        BigInteger e,
        BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(signedRequest);
        if (!TierAFrameRequestSigner.Verify(signedRequest, e, n))
            throw new InvalidOperationException(Reason("request-unsigned"));

        byte[] bytes = ComposeFixtureBytes(signedRequest.RequestHashBlake2b);
        var signedReceipt = TierAFrameReceiptSigner.Sign(
            TierAFrameReceiptSigner.Assemble(signedRequest, bytes, "image/png", e, n),
            d, e, n);

        return new TierAFrameProduction(signedReceipt, ImmutableArray.Create(bytes));
    }

    private static byte[] ComposeFixtureBytes(string requestHashHex)
    {
        using var ms = new MemoryStream();
        for (int i = 0; i < 64; i++)
        {
            var seed = Encoding.UTF8.GetBytes($"fixture-frame:{requestHashHex}:{i}");
            var h = Blake2bHash.Hash(seed, 32);
            ms.Write(h.Digest, 0, h.Digest.Length);
        }
        return ms.ToArray();
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
