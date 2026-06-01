// Bharat Cinema OS · Phase A sub-step A.3 · RenderHandoffReceipt.
//
// Emitted by the plan-driven runner at the END of A1..A5 to prove
// the render produced was bound to the originally signed plan.
// Downstream auditors verify: SourcePlanHashBlake2b matches the
// signed UpcPerformancePlanReceipt's PlanHashBlake2b, and
// DispatchPlanHashBlake2b matches the consumer's emitted
// RenderDispatchPlan.DispatchHashBlake2b.
//
// Schema tag: cinema.upc.handoff.v1
// Ns:        cinema.upc.handoff

namespace SharedLibrary.Intelligence.Upc.V1.Dispatch;

public sealed record RenderHandoffReceipt(
    string Schema,
    string JobId,
    string ProducedAtUtcIso,
    string SourcePlanHashBlake2b,
    string DispatchPlanHashBlake2b,
    string BundleHashBlake2b,
    string VideoArtifactHashBlake2b,
    string CounterfactualHashBlake2b,
    string HandoffHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.upc.handoff.v1";
}
