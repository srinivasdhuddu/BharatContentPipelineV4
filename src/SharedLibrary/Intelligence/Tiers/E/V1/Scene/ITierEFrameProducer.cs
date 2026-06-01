// Bharat Cinema OS · E5.H3 — Tier-E frame producer interface.

using System.Numerics;

namespace SharedLibrary.Intelligence.Tiers.E.V1.Scene;

public interface ITierEFrameProducer
{
    TierEFrameProduction Produce(
        TierESceneRequest signedRequest,
        int frameIndex,
        BigInteger d,
        BigInteger e,
        BigInteger n);
}
