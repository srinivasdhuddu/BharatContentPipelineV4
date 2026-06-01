// Bharat Cinema OS · Phase A sub-step A.2 · PerformancePlan consumer.
//
// AIM Law 4 enforcement point. Every render leg invocation MUST pass
// through Consume() first. The consumer:
//
//   1. Refuses null / unsigned plans.
//   2. Verifies the RSA signature under the supplied charter triple
//      BEFORE projecting. Tampering throws InvalidOperationException
//      with reason "upc.plan.consumer|signature-invalid".
//   3. Deterministically projects the signed plan into a signed
//      RenderDispatchPlan whose per-leg input hashes are derived
//      from the plan's component hashes via Blake2b-256 over a
//      canonical "(leg-tag)|(plan-hash)|(component-hash)" string.
//      Same plan + same charter triple → byte-identical dispatch.
//   4. Echoes the source plan hash so downstream receipts can
//      audit-trail back to the signed plan.
//
// Pure static. No state. No I/O. Ns "upc.plan.consumer".

using System;
using System.Numerics;
using System.Text;
using SharedLibrary.Intelligence.Upc.V1.Contract;
using SharedLibrary.Intelligence.Upc.V1.Dispatch;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Upc.V1.Consumer;

public static class PerformancePlanConsumerService
{
    public const string Ns = "upc.plan.consumer";

    /// <summary>
    /// AIM Law 4 entry point. Verifies the signed plan, then
    /// projects it to a signed RenderDispatchPlan. Throws with
    /// namespaced reason on any failure.
    /// </summary>
    public static RenderDispatchPlan Consume(
        UpcPerformancePlanReceipt signedPlan,
        BigInteger d,
        BigInteger eExp,
        BigInteger n)
    {
        if (signedPlan is null)
            throw new InvalidOperationException(Reason("plan-null"));
        if (string.IsNullOrEmpty(signedPlan.PlanHashBlake2b))
            throw new InvalidOperationException(Reason("plan-unsigned"));
        if (string.IsNullOrEmpty(signedPlan.SignatureHex))
            throw new InvalidOperationException(Reason("plan-unsigned"));

        if (!UpcPerformancePlanSigner.Verify(signedPlan, eExp, n))
            throw new InvalidOperationException(Reason("signature-invalid"));

        // Project per-leg input hashes deterministically. The
        // projection is a Blake2b-256 over the canonical UTF-8
        // string "leg-tag|plan-hash|component-hash". This guarantees
        //   (a) same signed plan + same charter triple → identical
        //       dispatch hashes (determinism witness);
        //   (b) any tamper to a component hash changes the leg
        //       input hash (downstream legs detect drift).
        var planHash = signedPlan.PlanHashBlake2b;

        var dispatch = RenderDispatchPlanSigner.Assemble(
            sourcePlanHashBlake2b:    planHash,
            storyNodeId:              signedPlan.StoryNodeId,
            nativityLane:             signedPlan.NativityLane,
            embodimentId:             signedPlan.EmbodimentId,
            beatId:                   signedPlan.BeatId,
            framesInputHashBlake2b:   ProjectLeg("A1.frames",   planHash, signedPlan.EnvironmentHashBlake2b),
            motionInputHashBlake2b:   ProjectLeg("A2.motion",   planHash, signedPlan.RigCurvesHashBlake2b),
            speechInputHashBlake2b:   ProjectLeg("A3.speech",   planHash, signedPlan.LipsyncCurvesHashBlake2b),
            muxInputHashBlake2b:      ProjectLeg("A4.mux",      planHash, signedPlan.BgmStemsHashBlake2b),
            assetsManifestHashBlake2b: ProjectLeg("A5.assets",  planHash, signedPlan.VfxCuesHashBlake2b));

        return RenderDispatchPlanSigner.Sign(dispatch, d, eExp, n);
    }

    /// <summary>
    /// Deterministic leg-input hash projector. Exposed for tests
    /// to assert byte-identical reprojection.
    /// </summary>
    public static string ProjectLeg(string legTag, string planHashBlake2b, string componentHashBlake2b)
    {
        if (string.IsNullOrEmpty(legTag))             throw new InvalidOperationException(Reason("leg-tag-empty"));
        if (string.IsNullOrEmpty(planHashBlake2b))    throw new InvalidOperationException(Reason("plan-hash-empty"));
        if (string.IsNullOrEmpty(componentHashBlake2b)) throw new InvalidOperationException(Reason("component-hash-empty"));

        var canonical = $"{legTag}|{planHashBlake2b}|{componentHashBlake2b}";
        var bytes = Encoding.UTF8.GetBytes(canonical);
        var hash = Blake2bHash.Hash(bytes, 32);
        return Convert.ToHexString(hash.Digest);
    }

    /// <summary>
    /// N3 — Counterfactual Plan Contract (additive sibling of
    /// <see cref="Consume"/>). Accepts only a signed
    /// <see cref="BoundPerformancePlan"/> alongside the in-band
    /// signed plan + signed counterfactual. Verifies the bound
    /// record, enforces the §6 contract via
    /// <see cref="BoundPerformancePlanGate"/>, asserts that the
    /// bound record's hashes match the supplied in-band signed
    /// pair, then projects via the existing <see cref="Consume"/>
    /// path. Single audit reason on any contract failure:
    /// "cinema.upc.plan.counterfactual|contract-violation".
    /// </summary>
    public static RenderDispatchPlan ConsumeBound(
        BoundPerformancePlan         bound,
        UpcPerformancePlanReceipt    signedPlan,
        CounterfactualRenderReceipt  signedCounterfactual,
        BigInteger d,
        BigInteger eExp,
        BigInteger n)
    {
        if (bound is null)
            throw new InvalidOperationException(BoundPerformancePlanSigner.Reason("bound-null"));
        if (!BoundPerformancePlanSigner.Verify(bound, eExp, n))
            throw new InvalidOperationException(BoundPerformancePlanSigner.Reason("contract-violation"));

        BoundPerformancePlanGate.Validate(signedPlan, signedCounterfactual, eExp, n);

        // The bound record's hashes must match the supplied in-band
        // pair byte-for-byte; otherwise the binding does not refer
        // to this (plan, cf) tuple.
        if (!string.Equals(bound.PlanHashBlake2b, signedPlan.PlanHashBlake2b, StringComparison.Ordinal))
            throw new InvalidOperationException(BoundPerformancePlanSigner.Reason("contract-violation"));
        if (!string.Equals(bound.CounterfactualHashBlake2b, signedCounterfactual.CounterfactualHashBlake2b, StringComparison.Ordinal))
            throw new InvalidOperationException(BoundPerformancePlanSigner.Reason("contract-violation"));

        return Consume(signedPlan, d, eExp, n);
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
