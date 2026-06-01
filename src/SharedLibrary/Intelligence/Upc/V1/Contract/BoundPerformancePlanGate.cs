// Bharat Cinema OS · N3 sub-step N3.3 · BoundPerformancePlanGate.
//
// Pure-static structural enforcer of the §6 counterfactual contract.
// Refuses any (plan, counterfactual) tuple that violates the
// contract with the SINGLE audit reason
// "cinema.upc.plan.counterfactual|contract-violation" — that is
// the only signal the orchestrator listens for.
//
// Contract rules (all must hold):
//   (a) plan signature verifies under (eExp, n).
//   (b) counterfactual signature verifies under (eExp, n).
//   (c) cf.ChosenPlanHashBlake2b == plan.PlanHashBlake2b (binding).
//   (d) cf.CounterfactualPlanHashBlake2b != plan.PlanHashBlake2b
//       (road-not-taken must actually differ).
//   (e) cf.RankingRationale is non-empty.

using System;
using System.Numerics;
using SharedLibrary.Intelligence.Upc.V1.Dispatch;

namespace SharedLibrary.Intelligence.Upc.V1.Contract;

public static class BoundPerformancePlanGate
{
    public const string Ns = "cinema.upc.plan.counterfactual.gate";

    public static void Validate(
        UpcPerformancePlanReceipt    plan,
        CounterfactualRenderReceipt  counterfactual,
        BigInteger                   eExp,
        BigInteger                   n)
    {
        if (plan is null)                              throw new InvalidOperationException(ContractViolation());
        if (counterfactual is null)                    throw new InvalidOperationException(ContractViolation());
        if (!UpcPerformancePlanSigner.Verify(plan, eExp, n))
                                                       throw new InvalidOperationException(ContractViolation());
        if (!CounterfactualRenderReceiptSigner.Verify(counterfactual, eExp, n))
                                                       throw new InvalidOperationException(ContractViolation());
        if (!string.Equals(counterfactual.ChosenPlanHashBlake2b, plan.PlanHashBlake2b, StringComparison.Ordinal))
                                                       throw new InvalidOperationException(ContractViolation());
        if (string.Equals(counterfactual.CounterfactualPlanHashBlake2b, plan.PlanHashBlake2b, StringComparison.Ordinal))
                                                       throw new InvalidOperationException(ContractViolation());
        if (string.IsNullOrWhiteSpace(counterfactual.RankingRationale))
                                                       throw new InvalidOperationException(ContractViolation());
    }

    /// <summary>The single audit-signal reason emitted on any contract refusal.</summary>
    private static string ContractViolation() =>
        BoundPerformancePlanSigner.Reason("contract-violation");

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
