// Bharat Cinema OS · N4 sub-step N4.2 · NativityBudgetSpend.
//
// One signed debit against a CulturalFidelityLicense, bound to the
// PerformancePlan it pays for. AIM §7.
//
// Schema tag: cinema.nativity.budget.spend.v1
// Ns:         cinema.nativity.budget.spend

namespace SharedLibrary.Intelligence.Nativity.V1.Budget;

public sealed record NativityBudgetSpend(
    string Schema,
    string NativityLaneTag,
    string PlanHashBlake2b,
    int    FidelitySpentBp,
    string Rationale,
    string SpendHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.nativity.budget.spend.v1";
}
