// Bharat Cinema OS Â· E2.B3 â€” Tier B depth producer interface.

using System.Numerics;

namespace SharedLibrary.Intelligence.Tiers.B.V1.Depth;

public interface ITierBDepthProducer
{
    TierBDepthProduction Produce(
        TierBDepthRequest signedRequest,
        BigInteger d,
        BigInteger e,
        BigInteger n);
}
