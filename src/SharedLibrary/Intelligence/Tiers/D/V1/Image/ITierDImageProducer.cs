// Bharat Cinema OS · E4.D3 — Tier-D image producer interface.

using System.Numerics;

namespace SharedLibrary.Intelligence.Tiers.D.V1.Image;

public interface ITierDImageProducer
{
    TierDImageProduction Produce(
        TierDImageRequest signedRequest,
        BigInteger d,
        BigInteger e,
        BigInteger n);
}
