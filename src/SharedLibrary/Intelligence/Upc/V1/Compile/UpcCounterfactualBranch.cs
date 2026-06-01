// Bharat Cinema OS · Tier 2.2 · UPC counterfactual branch.
//
// Records a single-axis-inverted variant of a compile reason-trace
// so the compile receipt carries a falsifiable "what-if" alongside
// the chosen plan. The counterfactual must hash differently from
// the chosen plan; that distinctness is asserted by the compile
// signer.

namespace SharedLibrary.Intelligence.Upc.V1.Compile;

/// <summary>
/// Counterfactual variant of a UpcCompileReasonTrace. Exactly one
/// axis is inverted (StoryCategory rotates +1 modulo 13). The
/// resulting hash must differ from the chosen-plan reason-trace
/// hash — otherwise the compile signer refuses the receipt.
/// </summary>
public sealed record UpcCounterfactualBranch(
    string InvertedAxis,
    string CounterfactualReasonTraceHashBlake2b,
    UpcCompileReasonTrace CounterfactualTrace)
{
    public const string SchemaTag = "cinema.upc.compile.counterfactual.v1";
}
