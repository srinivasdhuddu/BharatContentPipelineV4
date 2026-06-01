// Bharat Cinema OS Â· E2.B1 â€” Tier B depth request v1.
//
// Tier B real surface: 2.5D parallax. The depth-estimation
// request schema for the MiDaS-class model that powers Tier B
// per E2 DoD. Honest scope: schema + signer only; live MiDaS
// gated behind RUN_TIER_B_REAL_LIVE=1 and deferred.

namespace SharedLibrary.Intelligence.Tiers.B.V1.Depth;

public sealed record TierBDepthRequest(
    string Schema,
    string ShotId,
    string SourceImageHashBlake2b,
    string ModelTag,
    int WidthPx,
    int HeightPx,
    long Seed,
    string RequestHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.tier.b.real.depth.request.v1";
}
