// Bharat Cinema OS - Epic G1. CMS rig-curve deriver.
// Pure-static. Wraps the existing CmsRigCurveSigner.Assemble math
// into a cross-bound entry point: validates request + tensor + plan
// signatures and proves plan <-> tensor <-> embodiment coherence
// before producing the unsigned rig-curve receipt. Caller signs
// with CmsRigCurveSigner.Sign(receipt, d, e, n). Reason-trace
// cinema.cms.muscle. Retires substitution debt D1 (CMS unwired):
// UPC is no longer free to consume an arbitrary placeholder hash
// for rig curves; G6 will switch UPC to verify this deriver's
// signed output. Charter rule 12: no silent fallback - every
// binding failure throws with the namespace echoed in the reason.

using System;
using SharedLibrary.Intelligence.Cinema.V1;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.Upc.V1;

namespace SharedLibrary.Intelligence.Cms.V1;

public static class CmsRigCurveDeriver
{
    public const string Ns = "cinema.cms.muscle";

    /// <summary>
    /// Derive an unsigned <see cref="CmsRigCurveReceipt"/> from a
    /// signed (request, tensor, plan, embodimentId) tuple. All four
    /// must be present and mutually consistent:
    ///   - request must be signed (RequestHashBlake2b non-empty);
    ///   - tensor must be signed (TensorHashBlake2b non-empty);
    ///   - plan must be signed (PlanHashBlake2b non-empty);
    ///   - plan.EmbodimentId == embodimentId;
    ///   - plan.BeatId == tensor.BeatId;
    ///   - plan.SourceTensorHashBlake2b == tensor.TensorHashBlake2b.
    /// The actual biomechanics math is delegated to
    /// <see cref="CmsRigCurveSigner.Assemble"/> so the locked v1
    /// curve schema (5 ENS-derived axes) remains the single source
    /// of truth. The receipt returned is unsigned; the caller signs
    /// via <see cref="CmsRigCurveSigner.Sign"/>.
    /// </summary>
    public static CmsRigCurveReceipt Derive(
        CinemaOsRequest request,
        EnsEmotionalTensor tensor,
        UpcPerformancePlanReceipt plan,
        string embodimentId)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(tensor);
        ArgumentNullException.ThrowIfNull(plan);
        if (string.IsNullOrWhiteSpace(embodimentId))
            throw new InvalidOperationException(Reason("embodiment-id-empty"));
        if (string.IsNullOrEmpty(request.RequestHashBlake2b))
            throw new InvalidOperationException(Reason("request-unsigned"));
        if (string.IsNullOrEmpty(tensor.TensorHashBlake2b))
            throw new InvalidOperationException(Reason("tensor-unsigned"));
        if (string.IsNullOrEmpty(plan.PlanHashBlake2b))
            throw new InvalidOperationException(Reason("plan-unsigned"));
        if (!string.Equals(plan.EmbodimentId, embodimentId, StringComparison.Ordinal))
            throw new InvalidOperationException(Reason("plan-embodiment-mismatch"));
        if (!string.Equals(plan.BeatId, tensor.BeatId, StringComparison.Ordinal))
            throw new InvalidOperationException(Reason("plan-beat-mismatch"));
        if (!string.Equals(plan.SourceTensorHashBlake2b, tensor.TensorHashBlake2b, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(Reason("plan-tensor-hash-mismatch"));

        return CmsRigCurveSigner.Assemble(tensor, embodimentId);
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
