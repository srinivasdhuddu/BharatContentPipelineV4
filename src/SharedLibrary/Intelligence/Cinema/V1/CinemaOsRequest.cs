// Bharat Cinema OS - Phase B substrate. Signed operator request.
// Captures the five locked dials + JobId + UTC + seed. Reused by
// Phase A through Phase F as the deterministic root of every job.

namespace SharedLibrary.Intelligence.Cinema.V1;

/// <summary>
/// The five-dial signed entry point into Cinema OS. Bound to a JobId,
/// a UTC timestamp and a deterministic seed. Carries a Blake2b lineage
/// hash + RSA signature mirroring the ENS / UPC kernel pattern.
/// </summary>
public sealed record CinemaOsRequest(
    string JobId,
    StoryCategory StoryCategory,
    NativityLane NativityLane,
    OutputFormat OutputFormat,
    DimensionalStyle DimensionalStyle,
    SharedLibrary.Intelligence.NoIllusion.V1.PerformanceContractTag ContractTag,
    long Seed,
    string UtcIso,
    string RequestHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.os.request.v1";
}
