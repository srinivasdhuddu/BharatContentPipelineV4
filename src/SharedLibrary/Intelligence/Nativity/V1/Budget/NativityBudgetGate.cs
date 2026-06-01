// Bharat Cinema OS · N4 sub-step N4.4 · NativityBudgetGate.
//
// Pure-static structural enforcer of the §7 nativity cultural-fidelity
// budget contract. Refuses any (license, ledger, spend) tuple that
// violates the contract with the SINGLE audit reason
// "cinema.nativity.budget|fidelity-violation" — that is the only
// signal the orchestrator listens for.
//
// Contract rules (all must hold):
//   (a) license signature verifies under (eExp, n).
//   (b) ledger  signature verifies under (eExp, n).
//   (c) spend   signature verifies under (eExp, n).
//   (d) spend.NativityLaneTag == license.NativityLaneTag == ledger.NativityLaneTag.
//   (e) ledger.LicenseHashBlake2b == license.LicenseHashBlake2b.
//   (f) ledger.TotalSpentBp + spend.FidelitySpentBp <= license.LicensedFidelityBp.
//   (g) spend.SpendHashBlake2b not already in ledger.AcceptedSpendHashesBlake2b
//       (single-credit / no double-spend).
//
// The "audit reason" constant is intentionally
// "cinema.nativity.budget|fidelity-violation" — bound to the
// FAMILY namespace, not the per-record sub-namespace, so the
// orchestrator listens for one signal across the whole subsystem.

using System;
using System.Linq;
using System.Numerics;

namespace SharedLibrary.Intelligence.Nativity.V1.Budget;

public static class NativityBudgetGate
{
    public const string Ns           = "cinema.nativity.budget.gate";
    public const string FamilyNs     = "cinema.nativity.budget";
    public const string AuditDetail  = "fidelity-violation";

    public static void Authorize(
        CulturalFidelityLicense license,
        NativityBudgetLedger    ledger,
        NativityBudgetSpend     spend,
        BigInteger              eExp,
        BigInteger              n)
    {
        if (license is null) throw new InvalidOperationException(FidelityViolation());
        if (ledger  is null) throw new InvalidOperationException(FidelityViolation());
        if (spend   is null) throw new InvalidOperationException(FidelityViolation());

        if (!CulturalFidelityLicenseSigner.Verify(license, eExp, n))
            throw new InvalidOperationException(FidelityViolation());
        if (!NativityBudgetLedgerSigner.Verify(ledger, eExp, n))
            throw new InvalidOperationException(FidelityViolation());
        if (!NativityBudgetSpendSigner.Verify(spend, eExp, n))
            throw new InvalidOperationException(FidelityViolation());

        if (!string.Equals(spend.NativityLaneTag, license.NativityLaneTag, StringComparison.Ordinal))
            throw new InvalidOperationException(FidelityViolation());
        if (!string.Equals(spend.NativityLaneTag, ledger.NativityLaneTag, StringComparison.Ordinal))
            throw new InvalidOperationException(FidelityViolation());
        if (!string.Equals(ledger.LicenseHashBlake2b, license.LicenseHashBlake2b, StringComparison.Ordinal))
            throw new InvalidOperationException(FidelityViolation());

        // Overflow-safe in int domain because both totals capped by Max=10000.
        var projected = (long)ledger.TotalSpentBp + (long)spend.FidelitySpentBp;
        if (projected > license.LicensedFidelityBp)
            throw new InvalidOperationException(FidelityViolation());

        // Single-credit / double-spend refusal.
        if (ledger.AcceptedSpendHashesBlake2b.Any(h =>
                string.Equals(h, spend.SpendHashBlake2b, StringComparison.Ordinal)))
            throw new InvalidOperationException(FidelityViolation());
    }

    /// <summary>The single audit-signal reason emitted on any contract refusal.</summary>
    private static string FidelityViolation() => $"{FamilyNs}|{AuditDetail}";

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
