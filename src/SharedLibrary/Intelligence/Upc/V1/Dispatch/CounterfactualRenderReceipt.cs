// Bharat Cinema OS · Phase A sub-step A.1 · CounterfactualRenderReceipt.
//
// AIM Law 1 "no illusion" — when the convergence ladder yields more
// than one viable plan, the runner picks the canonical leg and
// RENDERS IT, but it MUST sign a CounterfactualRenderReceipt for
// the 2nd-best leg so the audit chain knows what was NOT rendered
// and why. The counterfactual is identity-only: it captures the
// 2nd plan's hash and the deterministic ranking score; no pixels
// are ever produced.
//
// Schema tag: cinema.upc.counterfactual.v1
// Ns:        cinema.upc.counterfactual

namespace SharedLibrary.Intelligence.Upc.V1.Dispatch;

public sealed record CounterfactualRenderReceipt(
    string Schema,
    string ChosenPlanHashBlake2b,
    string CounterfactualPlanHashBlake2b,
    string RankingRationale,
    string CounterfactualScoreBp,
    string CounterfactualHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.upc.counterfactual.v1";
}
