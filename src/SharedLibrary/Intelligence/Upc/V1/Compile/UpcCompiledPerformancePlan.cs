// Bharat Cinema OS · Tier 2.2 · UPC compiled-performance-plan receipt.
//
// Output of UpcPerformancePlanCompiler.Compile(CinemaOsRequest, ...).
// Bundles the chosen reason-trace, the single-axis counterfactual,
// and a signed (Blake2b + RSA textbook NES) compile hash binding
// both branches plus the source request.

namespace SharedLibrary.Intelligence.Upc.V1.Compile;

/// <summary>
/// Signed compile receipt. CompileHashBlake2b covers the canonical
/// JSON of the receipt with CompileHashBlake2b + SignatureHex
/// stripped (NES pattern, mirrors every other Cinema-runtime
/// signer).
/// </summary>
public sealed record UpcCompiledPerformancePlan(
    string Schema,
    string SourceRequestHashBlake2b,
    UpcCompileReasonTrace ReasonTrace,
    string ReasonTraceHashBlake2b,
    UpcCounterfactualBranch Counterfactual,
    string CompileHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.upc.compile.v1";
}
