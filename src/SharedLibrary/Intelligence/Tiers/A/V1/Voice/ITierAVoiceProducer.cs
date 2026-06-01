// Bharat Cinema OS Â· E1.T4 â€” Tier A voice production result + producer interface.

using System.Collections.Immutable;
using System.Numerics;

namespace SharedLibrary.Intelligence.Tiers.A.V1.Voice;

public sealed record TierAVoiceProduction(
    TierAVoiceReceipt SignedReceipt,
    ImmutableArray<short> Samples16);

public interface ITierAVoiceProducer
{
    TierAVoiceProduction Produce(
        TierAVoiceRequest signedRequest,
        BigInteger d,
        BigInteger e,
        BigInteger n);
}
