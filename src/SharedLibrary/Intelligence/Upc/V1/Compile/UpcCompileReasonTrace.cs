// Bharat Cinema OS · Tier 2.2 · UPC compile reason-trace.
//
// Deterministic derivation footprint produced by
// UpcPerformancePlanCompiler. Records the five dials + JobId +
// Seed + UtcIso plus the source CinemaOsRequest hash so any
// downstream auditor can re-derive the compile result without
// re-reading the request.

namespace SharedLibrary.Intelligence.Upc.V1.Compile;

/// <summary>
/// Reason-trace bound to a single Compile invocation. Echoes the
/// five-dial axes verbatim plus the source request hash so the
/// compile step is replayable from the receipt alone.
/// </summary>
public sealed record UpcCompileReasonTrace(
    string SourceRequestHashBlake2b,
    string JobId,
    long   Seed,
    string UtcIso,
    string StoryCategoryTag,
    int    NativityLaneNumber,
    int    OutputFormatNumber,
    int    DimensionalStyleNumber,
    string ContractTagTag,
    string DerivationPath)
{
    public const string SchemaTag = "cinema.upc.compile.reason-trace.v1";
}
