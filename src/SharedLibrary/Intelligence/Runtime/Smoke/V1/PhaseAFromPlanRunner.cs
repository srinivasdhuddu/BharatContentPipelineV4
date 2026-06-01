// Bharat Cinema OS · Phase A sub-step A.3 · plan-driven runner.
//
// AIM Law 4 entry point for the Phase A render pipeline. Replaces
// the free-form (jobId, text, fixedUtcIso) entry with a signed
// UpcPerformancePlanReceipt. The runner:
//
//   1. Calls PerformancePlanConsumerService.Consume(...) which
//      verifies the plan signature and projects a signed
//      RenderDispatchPlan. Tampered plans throw with reason
//      "upc.plan.consumer|signature-invalid".
//   2. Derives deterministic (jobId, text, fixedUtcIso) inputs
//      from the signed plan's hashes so the existing A1..A5
//      pipeline can run unchanged. Same plan + same charter triple
//      => byte-identical bundle.
//   3. Calls the existing PhaseAEndToEndSmoke.Run.
//   4. Signs a CounterfactualRenderReceipt for the 2nd plan
//      offered (Law-1 "no illusion" — record what we COULD have
//      rendered, render only the canonical leg).
//   5. Signs a RenderHandoffReceipt echoing the source plan hash
//      and the dispatch hash so downstream auditors can prove the
//      render produced was bound to this plan.
//
// Pure static. No state. Ns "cinema.upc.runner".

using System;
using System.Globalization;
using System.Numerics;
using SharedLibrary.Intelligence.Upc.V1;
using SharedLibrary.Intelligence.Upc.V1.Consumer;
using SharedLibrary.Intelligence.Upc.V1.Dispatch;

namespace SharedLibrary.Intelligence.Runtime.Smoke.V1;

public static class PhaseAFromPlanRunner
{
    public const string Ns = "cinema.upc.runner";

    public sealed record Result(
        RenderDispatchPlan Dispatch,
        PhaseAEndToEndSmoke.Result Smoke,
        CounterfactualRenderReceipt Counterfactual,
        RenderHandoffReceipt Handoff);

    /// <summary>
    /// AIM Law 4 — drive A1..A5 from a signed PerformancePlan.
    /// Both <paramref name="canonicalPlan"/> and
    /// <paramref name="counterfactualPlan"/> must be signed under
    /// the supplied charter triple. The canonical plan is what gets
    /// rendered; the counterfactual is recorded by hash only.
    /// </summary>
    public static Result RunFromPlan(
        UpcPerformancePlanReceipt canonicalPlan,
        UpcPerformancePlanReceipt counterfactualPlan,
        string fixedUtcIso,
        string rankingRationale,
        int counterfactualScoreBp,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        if (canonicalPlan is null)        throw new InvalidOperationException(Reason("canonical-plan-null"));
        if (counterfactualPlan is null)   throw new InvalidOperationException(Reason("counterfactual-plan-null"));
        if (string.IsNullOrWhiteSpace(fixedUtcIso))
            throw new InvalidOperationException(Reason("fixed-utc-empty"));

        // (1) Verify + project canonical plan.
        var dispatch = PerformancePlanConsumerService.Consume(canonicalPlan, d, eExp, n);

        // (4) Sign the counterfactual receipt BEFORE rendering, so
        //     the audit chain captures it even if the render fails.
        //     Verify the counterfactual plan itself is signed (we
        //     do not blindly accept any hash as "the alternative").
        if (!UpcPerformancePlanSigner.Verify(counterfactualPlan, eExp, n))
            throw new InvalidOperationException(Reason("counterfactual-signature-invalid"));

        var counterfactual = CounterfactualRenderReceiptSigner.Sign(
            CounterfactualRenderReceiptSigner.Assemble(
                chosenPlanHashBlake2b:         canonicalPlan.PlanHashBlake2b,
                counterfactualPlanHashBlake2b: counterfactualPlan.PlanHashBlake2b,
                rankingRationale:              rankingRationale,
                counterfactualScoreBp:         counterfactualScoreBp),
            d, eExp, n);

        // (2) Derive deterministic A1..A5 inputs from the signed plan.
        //     JobId  : first 16 chars of the dispatch hash (uniquely
        //              binds the rendered job to the projection).
        //     Text   : canonical descriptor that A3 (Piper) speaks.
        //              Determinism only requires byte-stability per
        //              plan — readability is a bonus.
        //     UTC iso: caller-supplied for replay control.
        var jobId = "plan-" + dispatch.DispatchHashBlake2b.Substring(0, 16);
        var text  = $"plan:{canonicalPlan.StoryNodeId}|beat:{canonicalPlan.BeatId}";

        // (3) Drive existing pipeline.
        var smoke = PhaseAEndToEndSmoke.Run(jobId, text, fixedUtcIso, d, eExp, n);

        // (5) Sign handoff receipt.
        var handoff = RenderHandoffReceiptSigner.Sign(
            RenderHandoffReceiptSigner.Assemble(
                jobId:                     jobId,
                producedAtUtcIso:          fixedUtcIso,
                sourcePlanHashBlake2b:     canonicalPlan.PlanHashBlake2b,
                dispatchPlanHashBlake2b:   dispatch.DispatchHashBlake2b,
                bundleHashBlake2b:         smoke.Bundle.BundleHashBlake2b,
                videoArtifactHashBlake2b:  smoke.Video.ArtifactHashBlake2b,
                counterfactualHashBlake2b: counterfactual.CounterfactualHashBlake2b),
            d, eExp, n);

        return new Result(dispatch, smoke, counterfactual, handoff);
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
