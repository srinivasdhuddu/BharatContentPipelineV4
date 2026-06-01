// Bharat Cinema OS Â· E1.T3 â€” Tier A frame producer interface.
//
// Adapter abstraction for Tier A real frame renders. CI uses the
// deterministic FixtureTierAFrameProducer. The live HTTP impl
// against gpt-image-1.5 is operator-boundary work, gated behind
// RUN_TIER_A_REAL_LIVE=1 and deferred to a separate ticket.

using System.Numerics;

namespace SharedLibrary.Intelligence.Tiers.A.V1.Frame;

public interface ITierAFrameProducer
{
    TierAFrameProduction Produce(
        TierAFrameRequest signedRequest,
        BigInteger d,
        BigInteger e,
        BigInteger n);
}
