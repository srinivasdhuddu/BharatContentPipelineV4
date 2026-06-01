// Bharat Cinema OS · N3 sub-step N3.1 · BoundPerformancePlan.
//
// Hard contract binding of (SignedPlan, SignedCounterfactual)
// per AIM §6 "Counterfactual cinema on every plan" — counterfactual
// is a CONTRACT FIELD, not an optional sibling. This bound record
// is what downstream consumers must accept; the bare plan no longer
// suffices once a call site adopts the contract.
//
// Schema tag: cinema.upc.plan.counterfactual.v1
// Ns:         cinema.upc.plan.counterfactual

namespace SharedLibrary.Intelligence.Upc.V1.Contract;

public sealed record BoundPerformancePlan(
    string Schema,
    string PlanHashBlake2b,
    string CounterfactualHashBlake2b,
    string BindingHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.upc.plan.counterfactual.v1";
}
