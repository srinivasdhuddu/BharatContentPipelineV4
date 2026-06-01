// Bharat Cinema OS Â· E1.T1 â€” Tier A frame request (signed).
//
// Schema v1 for a Tier A real-frame render request (e.g.
// gpt-image-1.5). Signed via TierAFrameRequestSigner. The request
// is the deterministic primitive feeding the frame producer (T3)
// and the cache (T2).

namespace SharedLibrary.Intelligence.Tiers.A.V1.Frame;

public sealed record TierAFrameRequest(
    string Schema,
    string ShotId,
    string Prompt,
    long Seed,
    string ModelTag,
    int WidthPx,
    int HeightPx,
    string RequestHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.tier.a.real.frame.request.v1";
}
