// Bharat Cinema OS · N4 sub-step N4.3 · NativityBudgetLedger.
//
// Signed roll-up of accepted spends for one nativity lane, bound to
// exactly one CulturalFidelityLicense. AIM §7. The
// AcceptedSpendHashesBlake2b list is canonicalised (sorted ordinal)
// so identical sets produce identical ledger hashes regardless of
// insertion order.
//
// Schema tag: cinema.nativity.budget.ledger.v1
// Ns:         cinema.nativity.budget.ledger

using System.Collections.Generic;

namespace SharedLibrary.Intelligence.Nativity.V1.Budget;

public sealed record NativityBudgetLedger(
    string                Schema,
    string                NativityLaneTag,
    string                LicenseHashBlake2b,
    IReadOnlyList<string> AcceptedSpendHashesBlake2b,
    int                   TotalSpentBp,
    string                LedgerHashBlake2b,
    string                SignatureHex)
{
    public const string SchemaTag = "cinema.nativity.budget.ledger.v1";
}
