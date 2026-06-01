// Bharat Cinema OS Â· E3.C3 â€” Tier C frame producer interface.

using System.Numerics;

namespace SharedLibrary.Intelligence.Tiers.C.V1.Scene;

public interface ITierCFrameProducer
{
    TierCFrameProduction Produce(
        TierCSceneRequest signedRequest,
        int frameIndex,
        BigInteger d,
        BigInteger e,
        BigInteger n);
}
